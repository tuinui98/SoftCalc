// TestOrder.cs - the test classes run one after another (owner 2026-12-22: tests failed now and then)
//
// The app keeps some state in statics its one UI thread owns: WindowMemory's places (each MainForm sets
// them), SvgIcon's cache of drawn icons (GDI+ bitmaps shared by every window), QrMakeDialog's picks. Test
// classes ran in parallel on their own threads, so one class's MainForm swapped another's window places
// (WindowMemoryTests got the defaults) and two classes could draw one cached bitmap at once.

[assembly: CollectionBehavior(DisableTestParallelization = true)]
