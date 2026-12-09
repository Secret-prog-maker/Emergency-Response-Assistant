namespace ERA;

/// <summary>
/// Local-only staff demo identities. These values are not authentication credentials for deployment.
/// The list can be edited by the Administrator role for prototype demonstration only.
/// </summary>
public sealed class StaffDemoAccount
{
    private static readonly List<StaffDemoAccount> Accounts = new()
    {
        new(
            "NURSE-01",
            "nurse123",
            "Nurse Maria Santos, RN",
            "School Nurse",
            "Campus Health Clinic",
            "Live Medical/Injury Alerts, Incident Management, Student & Professor Health Profiles, Emergency Log Documentation, Photo Viewer, History & Logs"),
        new(
            "ADMIN-01",
            "admin123",
            "Admin Elena Reyes",
            "Administrator",
            "School Administration",
            "Live Campus Alerts, Emergency History, Analytics, Local School Contacts Management, Campus Directory Management, Staff Account Management"),
        new(
            "SEC-01",
            "sec123",
            "Officer Ramon Cruz",
            "Campus Security",
            "Campus Security Office",
            "Security & Campus Safety Alerts, Incident Response, Photo Attachments, Non-medical Safety Documentation and History")
    };

    private StaffDemoAccount(string id, string password, string name, string role, string department, string permissions)
    {
        Id = id;
        Password = password;
        Name = name;
        Role = role;
        Department = department;
        Permissions = permissions;
    }

    public string Id { get; }
    public string Password { get; set; }
    public string Name { get; set; }
    public string Role { get; set; }
    public string Department { get; set; }
    public string Permissions { get; set; }
    public bool IsActive { get; set; } = true;

    public static StaffDemoAccount? Current { get; set; }
    public static IReadOnlyList<StaffDemoAccount> DemoAccounts => Accounts.AsReadOnly();
    public static StaffDemoAccount Default => Accounts.FirstOrDefault(account => account.IsActive) ?? Accounts[0];

    public static bool TryAuthenticate(string? staffId, string? password, out StaffDemoAccount? account)
    {
        string enteredId = (staffId ?? string.Empty).Trim();
        account = Accounts.FirstOrDefault(candidate =>
            candidate.IsActive
            && string.Equals(candidate.Id, enteredId, StringComparison.OrdinalIgnoreCase)
            && string.Equals(candidate.Password, password ?? string.Empty, StringComparison.Ordinal));
        return account is not null;
    }

    public static StaffDemoAccount? Find(string? staffId)
    {
        string enteredId = (staffId ?? string.Empty).Trim();
        return Accounts.FirstOrDefault(account =>
            string.Equals(account.Id, enteredId, StringComparison.OrdinalIgnoreCase));
    }

    public static bool TryAdd(
        string? staffId,
        string? password,
        string? name,
        string? role,
        string? department,
        out StaffDemoAccount? account)
    {
        string normalizedId = (staffId ?? string.Empty).Trim().ToUpperInvariant();
        account = null;
        if (normalizedId.Length == 0 || string.IsNullOrWhiteSpace(password)
            || string.IsNullOrWhiteSpace(name) || string.IsNullOrWhiteSpace(role)
            || string.IsNullOrWhiteSpace(department)
            || Accounts.Any(existing => string.Equals(existing.Id, normalizedId, StringComparison.OrdinalIgnoreCase)))
        {
            return false;
        }

        account = new StaffDemoAccount(
            normalizedId,
            password,
            name.Trim(),
            role.Trim(),
            department.Trim(),
            GetDefaultPermissions(role.Trim()))
        {
            IsActive = true
        };
        Accounts.Add(account);
        return true;
    }

    public static string GetDefaultPermissions(string role)
    {
        return role switch
        {
            "School Nurse" => "Live Medical/Injury Alerts, Incident Management, Student & Professor Health Profiles, Emergency Log Documentation, Photo Viewer, History & Logs",
            "Campus Security" => "Security & Campus Safety Alerts, Incident Response, Photo Attachments, Non-medical Safety Documentation and History",
            _ => "Live Campus Alerts, Emergency History, Analytics, Local School Contacts Management, Campus Directory Management, Staff Account Management"
        };
    }
}