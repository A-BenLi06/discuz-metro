param([string]$AppUserModelId)
if (!$AppUserModelId) {
    if ($PSVersionTable.PSEdition -eq 'Core') { Import-Module Appx -UseWindowsPowerShell -WarningAction SilentlyContinue }
    $package = Get-AppxPackage -Name DiscuzAssistantMetro
    if (!$package) { throw '请先部署 Windows 应用。' }
    $AppUserModelId = $package.PackageFamilyName + '!App'
}
$code = @'
using System;
using System.Runtime.InteropServices;
using System.Runtime.InteropServices.ComTypes;

namespace Activator
{
    [ComImport, Guid("2e941141-7f97-4756-ba1d-9decde894a3d"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    public interface IApplicationActivationManager
    {
        IntPtr ActivateApplication([In] string appUserModelId, [In] string arguments, [In] int options, [Out] out uint processId);
        IntPtr ActivateForFile([In] string appUserModelId, [In] IntPtr itemArray, [In] string verb, [Out] out uint processId);
        IntPtr ActivateForProtocol([In] string appUserModelId, [In] IntPtr itemArray, [Out] out uint processId);
    }

    [ComImport, Guid("45BA127D-10A8-46EA-8AB7-56EA9078943C"), ClassInterface(ClassInterfaceType.None)]
    public class ApplicationActivationManager { }

    public static class Runner
    {
        public static int Activate(string aumid)
        {
            uint pid;
            var mgr = (IApplicationActivationManager)(object)new ApplicationActivationManager();
            var hr = mgr.ActivateApplication(aumid, null, 0, out pid);
            Console.WriteLine("HR=0x" + hr.ToString("X8") + " PID=" + pid);
            return (int)hr;
        }
    }
}
'@
Add-Type -TypeDefinition $code
[Activator.Runner]::Activate($AppUserModelId)
