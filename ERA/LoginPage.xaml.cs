namespace ERA;

public partial class LoginPage : ContentPage
{
    readonly FirebaseService _fb;

    public LoginPage(FirebaseService fb)
    {
        InitializeComponent();
        _fb = fb;
        NavigationPage.SetHasNavigationBar(this, false);
    }


    //STUDENT

    private void OnStudentIdCompleted(object sender, EventArgs e)
    {
        PasswordEntry.Focus();
    }

    private async void OnStudentPasswordCompleted(object sender, EventArgs e)
    {
        await SubmitStudentLoginAsync();
    }


    private async void OnLoginButtonClicked(object sender, EventArgs e)
    {
        await SubmitStudentLoginAsync();
    }

    private async Task SubmitStudentLoginAsync()
    {
        try
        {
            string id = EmailEntry.Text?.Trim() ?? "";
            string email = id.Contains("@") ? id : id + "@era.test";

            var role = await _fb.LoginAsync(email, PasswordEntry.Text ?? "");

            if (role != "student")
            {
                await DisplayAlertAsync("Wrong login", "Please use the staff login.", "OK");
                return;
            }
            string? block = await _fb.GetAccessBlockAsync();
            if (block != null)
            {
                await DisplayAlertAsync("Account restricted", block, "OK");
                return;
            }

            PrototypeReportStore.SetCurrentStudent(_fb.StudentId, _fb.Name);
            try { await _fb.SaveStudentRecordAsync(); }
            catch (Exception ex) { System.Diagnostics.Debug.WriteLine(ex.Message); }
            try
            {
                await _fb.LoadStudentReportsAsync();
                await _fb.StartStudentStatusListenerAsync();
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine(ex.Message);
            }
            await Shell.Current.GoToAsync(nameof(HomePage));
        }
        catch (Exception ex)
        {
            string msg = ex.Message.Contains("INVALID_LOGIN_CREDENTIALS")
                ? "Wrong ID or password."
                : ex.Message.Contains("network", StringComparison.OrdinalIgnoreCase)
                    ? "No internet connection."
                    : "Could not sign in. Please try again.";

            await DisplayAlertAsync("Login failed", msg, "OK");
        }
    }









    //ADMIN

    private void OnAdminLoginLinkClicked(object sender, EventArgs e)
    {
        AdminAuthErrorBox.IsVisible = false;
        AdminPopupOverlay.IsVisible = true;
        AdminUsernameEntry.Focus();
    }

    private void OnStaffLoginClicked(object sender, EventArgs e)
    {
        OnAdminLoginLinkClicked(sender, e);
    }

    private void OnCloseAdminPopupClicked(object sender, EventArgs e)
    {
        AdminAuthErrorBox.IsVisible = false;
        AdminPasswordEntry.Text = string.Empty;
        AdminPopupOverlay.IsVisible = false;
    }

    private void OnAdminIdCompleted(object sender, EventArgs e)
    {
        AdminPasswordEntry.Focus();
    }

    private async void OnAdminPasswordCompleted(object sender, EventArgs e)
    {
        await AuthenticateStaffDemoAsync();
    }

    private async void OnAdminSubmitClicked(object sender, EventArgs e)
    {
        await AuthenticateStaffDemoAsync();
    }


    private async Task AuthenticateStaffDemoAsync()
    {
        AdminAuthErrorBox.IsVisible = false;

        string email = (AdminUsernameEntry.Text ?? "").Trim();
        string password = AdminPasswordEntry.Text ?? "";

        string role;
        try
        {
            role = await _fb.LoginAsync(email, password);
        }
        catch (Exception ex)
        {
            AdminAuthErrorBox.IsVisible = true;
            AdminPasswordEntry.Text = string.Empty;
            AdminPasswordEntry.Focus();
            System.Diagnostics.Debug.WriteLine(ex.Message);
            return;
        }

        AdminPasswordEntry.Text = string.Empty;

        string staffRole = role switch
        {
            "nurse" => "School Nurse",
            "security" => "Campus Security",
            "admin" => "Administrator",
            _ => ""
        };

        if (staffRole == "")
        {
            await DisplayAlertAsync("Wrong login", "This account is not a staff account.", "OK");
            return;
        }

        string staffDepartment = role switch
        {
            "nurse" => "Campus Health Clinic",
            "security" => "Campus Security Office",
            _ => "School Administration"
        };

        StaffDemoAccount? profile = StaffDemoAccount.Find(email);
        if (profile is null)
        {
            StaffDemoAccount.TryAdd(email, "firebase", email.Split('@')[0],
                staffRole, staffDepartment, out profile);
        }
        else
        {
            profile.Role = staffRole;
            profile.Department = staffDepartment;
            profile.Permissions = StaffDemoAccount.GetDefaultPermissions(staffRole);
            profile.IsActive = true;
        }

        StaffDemoAccount.Current = profile;

        if (role == "nurse" || role == "security" || role == "admin")
            await _fb.StartNurseListenerAsync();

        ContentPage roleDashboard = role switch
        {
            "nurse" => new SchoolNurseDashboardPage(),
            "security" => new CampusSecurityDashboardPage(),
            _ => new AdministratorDashboardPage()
        };

        var dashboardNavigation = new NavigationPage(roleDashboard)
        {
            BarBackgroundColor = Color.FromArgb("#232F3E"),
            BarTextColor = Colors.White
        };

        if (Shell.Current is not null)
            await Shell.Current.Navigation.PushModalAsync(dashboardNavigation);
        else
            await Navigation.PushModalAsync(dashboardNavigation);

        AdminPopupOverlay.IsVisible = false;
    }
}