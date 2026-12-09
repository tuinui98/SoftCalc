// QrPayload.cs - Texts in the forms phones act on (owner 2026-12-08, QR window round 1)
//
// Wi-Fi: the WIFI: form phones join a network from (the form ZXing reads,
// and the Android and iOS cameras): T: security, S: name, P: password,
// H:true for a hidden network. \ ; , : " in a value go with a \ before.

using System.Text;

namespace SoftCalc.Logic;

internal enum WifiSecurity
{
	Wpa,     // WPA, WPA2 and WPA3 all go as T:WPA
	Wep,
	None,
}

internal static class QrPayload
{
	public static string Wifi(string name, string password, WifiSecurity security, bool hidden)
	{
		var text = new StringBuilder("WIFI:");
		text.Append(security switch
		{
			WifiSecurity.Wpa => "T:WPA;",
			WifiSecurity.Wep => "T:WEP;",
			_ => "T:nopass;",
		});
		text.Append("S:").Append(Escape(name)).Append(';');
		if (security != WifiSecurity.None)
		{
			text.Append("P:").Append(Escape(password)).Append(';');
		}
		if (hidden)
		{
			text.Append("H:true;");
		}
		return text.Append(';').ToString();
	}

	private static string Escape(string value)
	{
		var text = new StringBuilder(value.Length);
		foreach (char c in value)
		{
			if (c is '\\' or ';' or ',' or ':' or '"')
			{
				text.Append('\\');
			}
			text.Append(c);
		}
		return text.ToString();
	}
}
