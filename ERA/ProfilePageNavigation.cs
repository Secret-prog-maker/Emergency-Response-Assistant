using System;
using System.Diagnostics;
using System.Threading.Tasks;
using Microsoft.Maui.Controls;

namespace ERA;

/// <summary>
/// Registers one unique Shell route for ERA.ProfilePage and safely opens it from any student tab.
/// </summary>
public static class ProfilePageNavigation
{
    private const string Route = "eraProfileDetails";
    private static readonly object RegistrationLock = new();
    private static bool _routeRegistered;

    public static async Task OpenAsync(Page sourcePage)
    {
        try
        {
            EnsureRouteRegistered();
            Shell? shell = Shell.Current;
            if (shell is null)
                throw new InvalidOperationException("No active Shell is available for profile navigation.");

            await shell.GoToAsync(Route);
        }
        catch (Exception exception)
        {
            Debug.WriteLine($"Profile navigation failed: {exception}");
            try
            {
                await sourcePage.DisplayAlertAsync(
                    "Profile unavailable",
                    "The student profile could not be opened. Confirm ProfilePage.xaml and its code-behind are included in the active MAUI project.",
                    "OK");
            }
            catch (Exception alertException)
            {
                Debug.WriteLine($"Could not show the profile navigation alert: {alertException}");
            }
        }
    }

    private static void EnsureRouteRegistered()
    {
        lock (RegistrationLock)
        {
            if (_routeRegistered)
                return;

            Routing.RegisterRoute(Route, typeof(ProfilePage));
            _routeRegistered = true;
        }
    }
}
