using ScreenTimer.Windows;

var exe = @"C:\Users\nunta\Data\source-code\personal\screen-timer\src\ScreenTimer.App\bin\Debug\net8.0-windows\ScreenTimer.App.exe";
var mgr = new WindowsAutoStartManager("ScreenTimerDiag", exe);

try
{
    Console.WriteLine($"Before: IsEnabled = {mgr.IsEnabled}");
    mgr.Enable();
    Console.WriteLine($"After Enable(): IsEnabled = {mgr.IsEnabled}");
    Console.WriteLine("Enable() succeeded — no exception.");
    mgr.Disable();
    Console.WriteLine($"After Disable(): IsEnabled = {mgr.IsEnabled}");
}
catch (Exception ex)
{
    Console.WriteLine("EXCEPTION from WindowsAutoStartManager:");
    Console.WriteLine(ex);
}
