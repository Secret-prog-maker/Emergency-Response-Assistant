namespace ERA;

public static class RememberedLogin
{
    public static async Task SaveAsync(string key, string email, string password)
    {
        try
        {
            await SecureStorage.Default.SetAsync($"{key}_email", email);
            await SecureStorage.Default.SetAsync($"{key}_password", password);
            Preferences.Default.Set($"{key}_remember", true);
        }
        catch { /* secure storage unavailable on this device */ }
    }

    public static async Task<(string Email, string Password)?> LoadAsync(string key)
    {
        try
        {
            if (!Preferences.Default.Get($"{key}_remember", false)) return null;
            string? e = await SecureStorage.Default.GetAsync($"{key}_email");
            string? p = await SecureStorage.Default.GetAsync($"{key}_password");
            if (string.IsNullOrEmpty(e)) return null;
            return (e, p ?? "");
        }
        catch
        {
            Clear(key);
            return null;
        }
    }

    public static void Clear(string key)
    {
        try
        {
            SecureStorage.Default.Remove($"{key}_email");
            SecureStorage.Default.Remove($"{key}_password");
        }
        catch { }
        Preferences.Default.Set($"{key}_remember", false);
    }
}