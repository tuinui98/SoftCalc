// ScannerPlugin.java - The APK's own camera for the QR view: CameraX with the hardware's zoom, read by zxing-cpp
//
// The web view's camera gives no zoom (pan-tilt-zoom is not offered to a
// WebView), so the APK shows CameraX's picture in a square laid over the
// page where the QR view keeps its camera box (owner 2026-12-20). The page
// sends that square's place (start, place) and stops the camera before a
// menu or form opens over it. Drawn and handled here, on the picture: the read box (a square
// in the middle, 70% of the picture's side), a pinch for the camera's zoom,
// a tap to focus there, the light button (crossed out when there is none),
// the camera switch, the mirror and the zoom. Each frame's middle square is read by zxing-cpp, the C++
// engine zxing-wasm is built from, turned over (light on dark) every other
// frame as on the web; a frame with codes goes to the page as "codes" with
// its read time and the frames since the last codes sent, and (unless the
// page is timing scans) the square as a grey JPEG: zxing-cpp's Android
// wrapper gives no module matrix, so the page reads that picture again with
// zxing-wasm to draw the code as read (owner 2026-12-21).
// A frame zxing-cpp reads nothing in gets a second look by QrGrid, for a
// version 1 QR code of strokes thinner than its modules, as a handwritten
// one; the clean code it gives is read, and sent as the picture (owner
// 2026-12-29).
// Early start (owner 2026-12-21): a cold start on the Scan QR link opens the
// camera here, hidden, while the web view still loads (load, before the
// page), so the camera's exposure and focus settle meanwhile; the page's
// start then only places it. Codes found before the page listens are kept
// for it (the first frame's); a camera the page does not ask for closes
// after EARLY_MS.

package io.github.tuinui98.softcalc;

import android.Manifest;
import android.app.AlertDialog;
import android.content.Context;
import android.content.Intent;
import android.content.SharedPreferences;
import android.net.Uri;
import android.os.Handler;
import android.os.Looper;
import android.util.Log;
import android.graphics.Bitmap;
import android.graphics.Canvas;
import android.graphics.Color;
import android.graphics.Paint;
import android.graphics.Path;
import android.graphics.Rect;
import android.graphics.RectF;
import android.util.Base64;
import android.util.Size;
import android.view.MotionEvent;
import android.view.ScaleGestureDetector;
import android.view.View;
import android.view.ViewGroup;
import android.widget.FrameLayout;

import androidx.camera.core.Camera;
import androidx.camera.core.CameraInfo;
import androidx.camera.core.CameraSelector;
import androidx.camera.core.FocusMeteringAction;
import androidx.camera.core.ImageAnalysis;
import androidx.camera.core.ImageProxy;
import androidx.camera.core.MeteringPoint;
import androidx.camera.core.Preview;
import androidx.camera.core.SurfaceOrientedMeteringPointFactory;
import androidx.camera.core.ZoomState;
import androidx.camera.core.resolutionselector.ResolutionSelector;
import androidx.camera.core.resolutionselector.ResolutionStrategy;
import androidx.camera.lifecycle.ProcessCameraProvider;
import androidx.camera.view.PreviewView;
import androidx.core.content.ContextCompat;
import androidx.lifecycle.LifecycleOwner;

import com.getcapacitor.JSArray;
import com.getcapacitor.JSObject;
import com.getcapacitor.PermissionState;
import com.getcapacitor.Plugin;
import com.getcapacitor.PluginCall;
import com.getcapacitor.PluginMethod;
import com.getcapacitor.annotation.CapacitorPlugin;
import com.getcapacitor.annotation.Permission;
import com.getcapacitor.annotation.PermissionCallback;
import com.google.common.util.concurrent.ListenableFuture;

import java.io.ByteArrayOutputStream;
import java.nio.ByteBuffer;
import java.util.ArrayList;
import java.util.Arrays;
import java.util.Comparator;
import java.util.List;
import java.util.concurrent.ExecutorService;
import java.util.concurrent.Executors;
import java.util.concurrent.TimeUnit;

import zxingcpp.BarcodeReader;

@CapacitorPlugin(name = "Scanner", permissions = { @Permission(strings = { Manifest.permission.CAMERA }, alias = "camera") })
public class ScannerPlugin extends Plugin
{
	private static final float BOX = 0.7f;    // the read box: 70% of the picture's shorter side
	private static final long EARLY_MS = 6000;    // an early camera the page does not ask for closes

	private FrameLayout frame;    // the square laid over the page: the picture and what is drawn on it
	private PreviewView preview;
	private ScanOverlay overlay;
	private ProcessCameraProvider provider;
	private Camera camera;
	private static final String PREFS = "scanner";    // the camera used last, and "mirror <name>" where the button was pressed
	private static final String LAST = "camera";
	private List<CameraInfo> cameras = new ArrayList<>();    // back ones first
	private int chosen;    // of cameras
	private AlertDialog cameraList;
	private ExecutorService reading;
	private BarcodeReader reader;
	private volatile boolean running;
	private volatile boolean firstFrame, firstCode;    // logged once a start, for the launch timing (owner 2026-12-21)
	private volatile boolean wantPicture = true;    // the square sent with codes found; off while timing
	private volatile boolean early;    // opened before the page asked (the Scan QR link, cold)
	private volatile JSObject earlyFound;    // the first codes found while early, sent once the page starts
	private PluginCall waitingStart;    // the page's start while an early camera is still binding
	private final Handler main = new Handler(Looper.getMainLooper());
	private final Runnable giveUp = () ->
	{
		if (early)
			close();
	};
	private int framesTried;    // every other frame is also read turned over
	private int framesSince;    // frames read since the last codes sent
	private long msSince;    // their read time, ms

	//==================================================================
	//  The page's calls
	//==================================================================
	// start({ x, y, side, clipTop }): CSS px of the square on the page; answers { zoom, torch } or rejects
	@PluginMethod
	public void start(PluginCall call)
	{
		wantPicture = !Boolean.FALSE.equals(call.getBoolean("picture", true));
		if (getPermissionState("camera") != PermissionState.GRANTED)
		{
			requestPermissionForAlias("camera", call, "cameraAnswered");
			return;
		}
		if (early && running)
		{
			getActivity().runOnUiThread(() ->
			{
				early = false;
				main.removeCallbacks(giveUp);
				Log.i("SoftCalcTime", "camera-early-taken " + System.currentTimeMillis());
				lay(call);
				if (camera != null)
					answer(call);
				else
					waitingStart = call;
				JSObject kept = earlyFound;
				earlyFound = null;
				if (kept != null)
					notifyListeners("codes", kept);    // the page listens before it starts
			});
			return;
		}
		open(call);
	}

	// A cold start on the Scan QR link: the camera opened now, before the page (owner 2026-12-21)
	@Override
	public void load()
	{
		Intent intent = getActivity().getIntent();
		Uri link = intent == null ? null : intent.getData();
		if (intent == null || !Intent.ACTION_VIEW.equals(intent.getAction()) || link == null
			|| !"qr".equals(link.getHost()) || !"/camera".equals(link.getPath()))
			return;
		if (getPermissionState("camera") != PermissionState.GRANTED)
			return;    // the page asks for it
		Log.i("SoftCalcTime", "camera-early " + System.currentTimeMillis());
		early = true;
		open(null);
	}

	@PermissionCallback
	private void cameraAnswered(PluginCall call)
	{
		if (getPermissionState("camera") == PermissionState.GRANTED)
			open(call);
		else
			call.reject("not allowed", "NotAllowedError");
	}

	// picture({ on }): the square sent with the codes found (off while the page times scans)
	@PluginMethod
	public void picture(PluginCall call)
	{
		wantPicture = !Boolean.FALSE.equals(call.getBoolean("on", true));
		call.resolve();
	}

	// place({ x, y, side, clipTop }): the square moved (the page scrolled or turned)
	@PluginMethod
	public void place(PluginCall call)
	{
		getActivity().runOnUiThread(() ->
		{
			lay(call);
			call.resolve();
		});
	}

	@PluginMethod
	public void stop(PluginCall call)
	{
		getActivity().runOnUiThread(() ->
		{
			close();
			call.resolve();
		});
	}

	@Override
	protected void handleOnDestroy()
	{
		close();
	}

	//==================================================================
	//  The camera
	//==================================================================
	// call: the page's start; null for an early camera (hidden until the page places it)
	private void open(PluginCall call)
	{
		Log.i("SoftCalcTime", "camera-open " + System.currentTimeMillis());
		firstFrame = firstCode = true;
		getActivity().runOnUiThread(() ->
		{
			boolean keepEarly = early && call == null;
			close();
			early = keepEarly;
			if (keepEarly)
				main.postDelayed(giveUp, EARLY_MS);
			Context context = getContext();
			frame = new FrameLayout(context);
			frame.setBackgroundColor(Color.BLACK);
			preview = new PreviewView(context);
			preview.setImplementationMode(PreviewView.ImplementationMode.COMPATIBLE);    // a TextureView: clips with the square
			preview.setScaleType(PreviewView.ScaleType.FILL_CENTER);
			overlay = new ScanOverlay(context);
			frame.addView(preview, new FrameLayout.LayoutParams(ViewGroup.LayoutParams.MATCH_PARENT, ViewGroup.LayoutParams.MATCH_PARENT));
			frame.addView(overlay, new FrameLayout.LayoutParams(ViewGroup.LayoutParams.MATCH_PARENT, ViewGroup.LayoutParams.MATCH_PARENT));
			ViewGroup content = getActivity().findViewById(android.R.id.content);
			content.addView(frame, new FrameLayout.LayoutParams(1, 1));
			if (call != null)
				lay(call);
			else
				frame.setAlpha(0f);

			reader = new BarcodeReader();
			reader.getOptions().setTryHarder(true);
			reader.getOptions().setTryRotate(true);
			reader.getOptions().setMaxNumberOfSymbols(32);
			reading = Executors.newSingleThreadExecutor();
			framesTried = framesSince = 0;
			msSince = 0;
			running = true;

			ListenableFuture<ProcessCameraProvider> future = ProcessCameraProvider.getInstance(context);
			future.addListener(() ->
			{
				try
				{
					bind(future.get(), call);
				}
				catch (Exception error)
				{
					PluginCall asked = call != null ? call : waitingStart;
					close();
					if (asked != null)
						asked.reject("The camera did not start: " + error.getMessage(), "NotReadableError");
				}
			}, ContextCompat.getMainExecutor(context));
		});
	}

	private void bind(ProcessCameraProvider found, PluginCall call)
	{
		if (!running)
		{
			if (call != null)
				call.reject("stopped");
			return;
		}
		provider = found;
		cameras = new ArrayList<>(provider.getAvailableCameraInfos());
		if (cameras.isEmpty())
			throw new IllegalStateException("no camera");
		cameras.sort(Comparator.comparingInt(ScannerPlugin::facingOrder));
		// the one used last (owner 2026-12-30), or the first when it is gone or does not start
		int last = Math.max(0, Arrays.asList(cameraNames()).indexOf(prefs().getString(LAST, "")));
		try
		{
			use(last);
		}
		catch (Exception error)
		{
			if (last == 0)
				throw error;
			use(0);
		}
		PluginCall asked = call != null ? call : waitingStart;
		waitingStart = null;
		if (asked != null)
			answer(asked);
	}

	private SharedPreferences prefs()
	{
		return getContext().getSharedPreferences(PREFS, Context.MODE_PRIVATE);
	}

	private static int facingOrder(CameraInfo info)
	{
		int facing = info.getLensFacing();
		return facing == CameraSelector.LENS_FACING_BACK ? 0 : facing == CameraSelector.LENS_FACING_FRONT ? 1 : 2;
	}

	// "Back camera", "Front camera", "Back camera 2"
	private String[] cameraNames()
	{
		String[] kinds = { "Back camera", "Front camera", "Other camera" };
		int[] counts = new int[kinds.length];
		String[] names = new String[cameras.size()];
		for (int i = 0; i < names.length; i++)
		{
			int kind = facingOrder(cameras.get(i)), count = ++counts[kind];
			names[i] = count > 1 ? kinds[kind] + " " + count : kinds[kind];
		}
		return names;
	}

	// The button on the picture (owner 2026-12-29): two cameras, the other one; more, a list
	private void pickCamera()
	{
		if (cameras.size() == 2)
		{
			switchTo(1 - chosen);
			return;
		}
		cameraList = new AlertDialog.Builder(getActivity())
			.setSingleChoiceItems(cameraNames(), chosen, (dialog, which) ->
			{
				dialog.dismiss();
				switchTo(which);
			})
			.show();
	}

	// The page is told the camera's name, and why when it did not start (the one before runs on)
	private void switchTo(int index)
	{
		if (!running || provider == null || index == chosen || index >= cameras.size())
			return;
		int before = chosen;
		JSObject now = new JSObject();
		now.put("name", cameraNames()[index]);
		try
		{
			use(index);
			prefs().edit().putString(LAST, cameraNames()[index]).apply();
		}
		catch (Exception error)
		{
			now.put("error", String.valueOf(error.getMessage()));
			use(before);
		}
		now.put("focus", overlay.focuses);
		notifyListeners("camera", now);
	}

	private void use(int index)
	{
		// 1920x1080 if the camera has it, as on the web: thin bars need the pixels
		ResolutionSelector size = new ResolutionSelector.Builder()
			.setResolutionStrategy(new ResolutionStrategy(new Size(1920, 1080), ResolutionStrategy.FALLBACK_RULE_CLOSEST_HIGHER_THEN_LOWER))
			.build();
		Preview shown = new Preview.Builder().setResolutionSelector(size).build();
		shown.setSurfaceProvider(preview.getSurfaceProvider());
		ImageAnalysis analysis = new ImageAnalysis.Builder()
			.setResolutionSelector(size)
			.setBackpressureStrategy(ImageAnalysis.STRATEGY_KEEP_ONLY_LATEST)
			.build();
		analysis.setAnalyzer(reading, this::analyze);
		provider.unbindAll();
		camera = provider.bindToLifecycle((LifecycleOwner) getActivity(), cameras.get(index).getCameraSelector(), shown, analysis);
		chosen = index;
		ZoomState zoom = camera.getCameraInfo().getZoomState().getValue();
		overlay.switchable = cameras.size() > 1;
		overlay.ringX = -1;
		// a front camera's focus is often fixed: a tap then sets only its brightness
		overlay.focuses = camera.getCameraInfo().isFocusMeteringSupported(new FocusMeteringAction.Builder(
			new SurfaceOrientedMeteringPointFactory(1f, 1f).createPoint(0.5f, 0.5f), FocusMeteringAction.FLAG_AF).build());
		mirror(prefs().getBoolean("mirror " + cameraNames()[index], facesUser()));
		overlay.torchOn = false;
		overlay.torchable = camera.getCameraInfo().hasFlashUnit();
		overlay.zoom = zoom == null ? 1f : zoom.getZoomRatio();
		overlay.invalidate();
	}

	private boolean facesUser()
	{
		return cameras.get(chosen).getLensFacing() == CameraSelector.LENS_FACING_FRONT;
	}

	// Only the picture shown: the frames read are the camera's own. PreviewView mirrors a front camera by itself
	private void mirror(boolean on)
	{
		overlay.mirrored = on;
		preview.setScaleX(on == facesUser() ? 1f : -1f);
		overlay.invalidate();
	}

	// The page's start answered: how far the camera zooms, whether it has a light, and whether a tap focuses
	private void answer(PluginCall call)
	{
		Camera now = camera;
		ZoomState zoom = now == null ? null : now.getCameraInfo().getZoomState().getValue();
		JSObject answer = new JSObject();
		answer.put("zoomMax", zoom == null ? 1 : zoom.getMaxZoomRatio());
		answer.put("torch", overlay != null && overlay.torchable);
		answer.put("focus", overlay != null && overlay.focuses);
		call.resolve(answer);
	}

	private void close()
	{
		running = false;
		early = false;
		earlyFound = null;
		main.removeCallbacks(giveUp);
		if (waitingStart != null)
			waitingStart.reject("stopped");
		waitingStart = null;
		if (provider != null)
			provider.unbindAll();
		provider = null;
		camera = null;
		if (cameraList != null)
			cameraList.dismiss();
		cameraList = null;
		if (reading != null)
			reading.shutdown();
		reading = null;
		if (frame != null && frame.getParent() != null)
			((ViewGroup) frame.getParent()).removeView(frame);
		frame = null;
		preview = null;
		overlay = null;
	}

	// The square where the page has it: CSS px to the screen's, the part above clipTop hidden (under the page's bar)
	private void lay(PluginCall call)
	{
		if (frame == null)
			return;
		frame.setAlpha(1f);
		float density = getContext().getResources().getDisplayMetrics().density;
		int[] web = new int[2], root = new int[2];
		getBridge().getWebView().getLocationOnScreen(web);
		((View) frame.getParent()).getLocationOnScreen(root);
		double x = call.getDouble("x", 0.0), y = call.getDouble("y", 0.0), side = call.getDouble("side", 1.0);
		double clipTop = call.getDouble("clipTop", 0.0);
		int px = (int) Math.round(side * density);
		FrameLayout.LayoutParams params = (FrameLayout.LayoutParams) frame.getLayoutParams();
		params.width = params.height = px;
		frame.setLayoutParams(params);
		frame.setX(web[0] - root[0] + (float) (x * density));
		frame.setY(web[1] - root[1] + (float) (y * density));
		int hidden = (int) Math.round(Math.max(0, clipTop - y) * density);
		frame.setClipBounds(hidden > 0 ? new Rect(0, Math.min(hidden, px), px, px) : null);
		if (overlay != null)
			overlay.hiddenTop = hidden;
	}

	//==================================================================
	//  Reading the frames (the reading thread)
	//==================================================================
	private void analyze(ImageProxy image)
	{
		try
		{
			if (!running)
				return;
			int w = image.getWidth(), h = image.getHeight();
			int side = Math.round(Math.min(w, h) * BOX);
			image.setCropRect(new Rect((w - side) / 2, (h - side) / 2, (w - side) / 2 + side, (h - side) / 2 + side));
			reader.getOptions().setTryInvert(framesTried++ % 2 == 1);
			long began = System.nanoTime();
			List<BarcodeReader.Result> good = readable(reader.read(image));
			Bitmap clean = null;
			if (good.isEmpty())
			{
				boolean[][] modules = QrGrid.read(upright(image, side), side, side);
				if (modules != null)
				{
					clean = drawn(modules);
					good = readable(reader.read(clean, new Rect(0, 0, clean.getWidth(), clean.getHeight()), 0));
				}
			}
			long ms = Math.round((System.nanoTime() - began) / 1e6);
			framesSince++;
			msSince += ms;
			if (firstFrame)
			{
				firstFrame = false;
				Log.i("SoftCalcTime", "camera-first-frame " + System.currentTimeMillis() + " " + w + "x" + h + " read " + ms + " ms");
			}
			if (good.isEmpty() || !running)
				return;
			if (firstCode)
			{
				firstCode = false;
				Log.i("SoftCalcTime", "camera-first-code " + System.currentTimeMillis() + " read " + ms + " ms");
			}
			// top to bottom, then left to right, as the web reads a picture
			good.sort((a, b) ->
			{
				int ay = a.getPosition().getTopLeft().y, by = b.getPosition().getTopLeft().y;
				return Math.abs(ay - by) > side / 20 ? Integer.compare(ay, by) : Integer.compare(a.getPosition().getTopLeft().x, b.getPosition().getTopLeft().x);
			});
			JSArray codes = new JSArray();
			for (BarcodeReader.Result result : good)
			{
				JSObject code = new JSObject();
				code.put("text", result.getText());
				code.put("format", result.getFormat().name());
				code.put("ecLevel", result.getEcLevel());
				// the symbol's version (QR 1-40, Micro QR, Data Matrix size...) for the timing log (owner 2026-12-21)
				Object version = result.getExtra() == null ? null : result.getExtra().get("Version");
				if (version != null)
					code.put("version", String.valueOf(version));
				codes.put(code);
			}
			JSObject found = new JSObject();
			found.put("codes", codes);
			found.put("decodeMs", ms);
			found.put("frames", framesSince);
			found.put("ms", msSince);
			found.put("size", side + "x" + side);
			ScanOverlay shown = overlay;
			found.put("zoom", shown == null ? 1 : Math.round(shown.zoom * 10) / 10.0);
			if (wantPicture)
				found.put("picture", clean != null ? jpeg(clean) : square(image, (w - side) / 2, (h - side) / 2, side));
			framesSince = 0;
			msSince = 0;
			if (early)
			{
				// before the page asks: the first codes kept for it
				if (earlyFound == null)
					earlyFound = found;
				return;
			}
			notifyListeners("codes", found);
		}
		catch (Exception error)
		{
			// a frame that cannot be read is skipped
		}
		finally
		{
			image.close();
		}
	}

	private static List<BarcodeReader.Result> readable(List<BarcodeReader.Result> results)
	{
		List<BarcodeReader.Result> good = new ArrayList<>();
		for (BarcodeReader.Result result : results)
			if (result.getError() == null && result.getText() != null && !result.getText().isEmpty())
				good.add(result);
		return good;
	}

	// The frame's middle square the way up the screen shows it
	private static byte[] upright(ImageProxy image, int side)
	{
		ImageProxy.PlaneProxy plane = image.getPlanes()[0];
		ByteBuffer bytes = plane.getBuffer();
		int rowStride = plane.getRowStride(), pixelStride = plane.getPixelStride();
		int left = (image.getWidth() - side) / 2, top = (image.getHeight() - side) / 2, last = side - 1;
		int turn = image.getImageInfo().getRotationDegrees();
		byte[] pixels = new byte[side * side];
		for (int y = 0; y < side; y++)
		{
			for (int x = 0; x < side; x++)
			{
				int fromX = turn == 90 ? y : turn == 180 ? last - x : turn == 270 ? last - y : x;
				int fromY = turn == 90 ? last - x : turn == 180 ? last - y : turn == 270 ? x : y;
				pixels[y * side + x] = bytes.get((top + fromY) * rowStride + (left + fromX) * pixelStride);
			}
		}
		return pixels;
	}

	private static Bitmap drawn(boolean[][] modules)
	{
		int scale = 8, edge = 4, side = (modules.length + 2 * edge) * scale;
		int[] pixels = new int[side * side];
		for (int y = 0; y < side; y++)
		{
			for (int x = 0; x < side; x++)
			{
				int row = y / scale - edge, column = x / scale - edge;
				boolean dark = row >= 0 && column >= 0 && row < modules.length && column < modules.length && modules[row][column];
				pixels[y * side + x] = dark ? Color.BLACK : Color.WHITE;
			}
		}
		return Bitmap.createBitmap(pixels, side, side, Bitmap.Config.ARGB_8888);
	}

	// The frame's middle square, its brightness (the Y plane) as a grey JPEG in base64
	private static String square(ImageProxy image, int left, int top, int side)
	{
		ImageProxy.PlaneProxy plane = image.getPlanes()[0];
		ByteBuffer bytes = plane.getBuffer();
		int rowStride = plane.getRowStride(), pixelStride = plane.getPixelStride();
		int[] pixels = new int[side * side];
		for (int y = 0; y < side; y++)
		{
			int row = (top + y) * rowStride + left * pixelStride;
			for (int x = 0; x < side; x++)
			{
				int v = bytes.get(row + x * pixelStride) & 0xff;
				pixels[y * side + x] = 0xff000000 | (v << 16) | (v << 8) | v;
			}
		}
		return jpeg(Bitmap.createBitmap(pixels, side, side, Bitmap.Config.ARGB_8888));
	}

	private static String jpeg(Bitmap bitmap)
	{
		ByteArrayOutputStream out = new ByteArrayOutputStream();
		bitmap.compress(Bitmap.CompressFormat.JPEG, 92, out);
		bitmap.recycle();
		return Base64.encodeToString(out.toByteArray(), Base64.NO_WRAP);
	}

	//==================================================================
	//  What is drawn on the picture, and the fingers on it
	//==================================================================
	private class ScanOverlay extends View
	{
		float zoom = 1f;
		boolean torchable, torchOn, switchable, mirrored, focuses;
		int hiddenTop;    // px under the page's bar
		private float ringX = -1, ringY;
		private long ringUntil;
		private final float dp;
		private final Paint line = new Paint(Paint.ANTI_ALIAS_FLAG);
		private final Paint fill = new Paint(Paint.ANTI_ALIAS_FLAG);
		private final Paint text = new Paint(Paint.ANTI_ALIAS_FLAG);
		private final ScaleGestureDetector pinch;
		private float downX, downY;
		private boolean gestureMoved;

		ScanOverlay(Context context)
		{
			super(context);
			dp = context.getResources().getDisplayMetrics().density;
			line.setStyle(Paint.Style.STROKE);
			line.setStrokeWidth(2 * dp);
			line.setStrokeCap(Paint.Cap.ROUND);
			line.setStrokeJoin(Paint.Join.ROUND);
			text.setColor(Color.WHITE);
			text.setTextSize(13 * dp);
			text.setTextAlign(Paint.Align.CENTER);
			pinch = new ScaleGestureDetector(context, new ScaleGestureDetector.SimpleOnScaleGestureListener()
			{
				@Override
				public boolean onScale(ScaleGestureDetector detector)
				{
					Camera now = camera;
					ZoomState state = now == null ? null : now.getCameraInfo().getZoomState().getValue();
					if (state == null)
						return true;
					float wanted = Math.max(state.getMinZoomRatio(), Math.min(state.getMaxZoomRatio(), zoom * detector.getScaleFactor()));
					zoom = wanted;
					now.getCameraControl().setZoomRatio(wanted);
					invalidate();
					return true;
				}
			});
		}

		private RectF torchButton()
		{
			return new RectF(8 * dp, hiddenTop + 8 * dp, 48 * dp, hiddenTop + 48 * dp);
		}

		private RectF switchButton()
		{
			return new RectF(56 * dp, hiddenTop + 8 * dp, 96 * dp, hiddenTop + 48 * dp);
		}

		// next to the switch, or in its place with one camera
		private RectF mirrorButton()
		{
			RectF button = switchButton();
			if (switchable)
				button.offset(48 * dp, 0);
			return button;
		}

		@Override
		public boolean onTouchEvent(MotionEvent event)
		{
			pinch.onTouchEvent(event);
			switch (event.getActionMasked())
			{
				case MotionEvent.ACTION_DOWN:
					downX = event.getX();
					downY = event.getY();
					gestureMoved = false;
					break;
				case MotionEvent.ACTION_POINTER_DOWN:
					gestureMoved = true;
					break;
				case MotionEvent.ACTION_MOVE:
					if (Math.hypot(event.getX() - downX, event.getY() - downY) > 12 * dp)
						gestureMoved = true;
					break;
				case MotionEvent.ACTION_UP:
					if (!gestureMoved)
						tapped(event.getX(), event.getY());
					break;
				default:
					break;
			}
			return true;
		}

		private void tapped(float x, float y)
		{
			Camera now = camera;
			if (now == null)
				return;
			if (torchButton().contains(x, y))
			{
				if (torchable)
				{
					torchOn = !torchOn;
					now.getCameraControl().enableTorch(torchOn);
					invalidate();
				}
				return;
			}
			if (switchable && switchButton().contains(x, y))
			{
				pickCamera();
				return;
			}
			if (mirrorButton().contains(x, y))
			{
				ringX = -1;
				mirror(!mirrored);
				prefs().edit().putBoolean("mirror " + cameraNames()[chosen], mirrored).apply();
				return;
			}
			PreviewView view = preview;
			if (view == null)
				return;
			// the picture turned over by the button: the point is where the camera has it
			MeteringPoint point = view.getMeteringPointFactory().createPoint(view.getScaleX() < 0 ? view.getWidth() - x : x, y);
			now.getCameraControl().startFocusAndMetering(
				new FocusMeteringAction.Builder(point).setAutoCancelDuration(3, TimeUnit.SECONDS).build());
			if (!focuses)
			{
				notifyListeners("nofocus", new JSObject());
				return;
			}
			ringX = x;
			ringY = y;
			ringUntil = System.currentTimeMillis() + 2500;
			invalidate();
			postInvalidateDelayed(2550);
		}

		@Override
		protected void onDraw(Canvas canvas)
		{
			float w = getWidth(), h = getHeight();
			// the read box: 70% of the square, in its middle
			float side = Math.min(w, h) * BOX;
			line.setColor(Color.argb(204, 255, 255, 255));
			canvas.drawRoundRect(new RectF((w - side) / 2, (h - side) / 2, (w + side) / 2, (h + side) / 2), 6 * dp, 6 * dp, line);
			if (ringX >= 0 && System.currentTimeMillis() < ringUntil)
			{
				line.setColor(Color.WHITE);
				canvas.drawCircle(ringX, ringY, 28 * dp, line);
			}
			if (zoom > 1.05f)
			{
				String label = String.format(java.util.Locale.ROOT, "%.1fx", zoom);
				float tw = text.measureText(label) + 16 * dp;
				fill.setColor(Color.argb(140, 0, 0, 0));
				RectF pill = new RectF(w - 8 * dp - tw, hiddenTop + 8 * dp, w - 8 * dp, hiddenTop + 30 * dp);
				canvas.drawRoundRect(pill, 10 * dp, 10 * dp, fill);
				canvas.drawText(label, pill.centerX(), pill.centerY() + 4.5f * dp, text);
			}
			drawTorch(canvas);
			if (switchable)
				drawSwitch(canvas);
			drawMirror(canvas);
		}

		// Two triangles either side of a line, the second filled when mirrored: as the web's button
		private void drawMirror(Canvas canvas)
		{
			RectF button = mirrorButton();
			fill.setColor(Color.argb(140, 0, 0, 0));
			canvas.drawOval(button, fill);
			int color = mirrored ? Color.rgb(255, 213, 74) : Color.WHITE;
			line.setColor(color);
			float unit = 22 * dp / 24, x = button.centerX(), y = button.centerY();
			canvas.drawLine(x, y - 9 * unit, x, y + 9 * unit, line);
			for (int way = -1; way <= 1; way += 2)
			{
				Path half = new Path();
				half.moveTo(x + way * 3.5f * unit, y - 5 * unit);
				half.lineTo(x + way * 3.5f * unit, y + 5 * unit);
				half.lineTo(x + way * 9 * unit, y + 5 * unit);
				half.close();
				if (mirrored && way > 0)
				{
					fill.setColor(color);
					canvas.drawPath(half, fill);
				}
				canvas.drawPath(half, line);
			}
		}

		// Two arrows round: as the web's switch button
		private void drawSwitch(Canvas canvas)
		{
			RectF button = switchButton();
			fill.setColor(Color.argb(140, 0, 0, 0));
			canvas.drawOval(button, fill);
			line.setColor(Color.WHITE);
			float unit = 22 * dp / 24, x = button.centerX(), y = button.centerY();
			RectF round = new RectF(x - 8 * unit, y - 8 * unit, x + 8 * unit, y + 8 * unit);
			for (int way = 1; way >= -1; way -= 2)
			{
				Path arrow = new Path();
				arrow.addArc(round, way > 0 ? 180 : 0, 138);
				arrow.moveTo(x + way * 6 * unit, y - way * 9 * unit);
				arrow.lineTo(x + way * 6 * unit, y - way * 5.35f * unit);
				arrow.lineTo(x + way * 2.35f * unit, y - way * 5.35f * unit);
				canvas.drawPath(arrow, line);
			}
		}

		// The light button: a torch (its head lit when on), crossed out and pale when the camera has none
		private void drawTorch(Canvas canvas)
		{
			RectF button = torchButton();
			fill.setColor(Color.argb(140, 0, 0, 0));
			canvas.drawOval(button, fill);
			float unit = 22 * dp / 24, left = button.centerX() - 11 * dp, top = button.centerY() - 11 * dp;
			int color = !torchable ? Color.argb(153, 255, 255, 255) : torchOn ? Color.rgb(255, 213, 74) : Color.WHITE;
			line.setColor(color);
			Path head = new Path();
			head.moveTo(left + 7 * unit, top + 3 * unit);
			head.lineTo(left + 17 * unit, top + 3 * unit);
			head.lineTo(left + 15 * unit, top + 9 * unit);
			head.lineTo(left + 9 * unit, top + 9 * unit);
			head.close();
			if (torchOn)
			{
				fill.setColor(color);
				canvas.drawPath(head, fill);
			}
			canvas.drawPath(head, line);
			canvas.drawRect(left + 9 * unit, top + 9 * unit, left + 15 * unit, top + 21 * unit, line);
			canvas.drawLine(left + 12 * unit, top + 13 * unit, left + 12 * unit, top + 15 * unit, line);
			if (!torchable)
				canvas.drawLine(left + 4 * unit, top + 4 * unit, left + 20 * unit, top + 20 * unit, line);
		}
	}
}
