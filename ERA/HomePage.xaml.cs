using System.Globalization;

namespace ERA;

public partial class HomePage : ContentPage
{
    readonly FirebaseService _fb;
    public HomePage(FirebaseService fb)
	{
		InitializeComponent();
        _fb = fb;
        UpdateHomeDate();
        ProfileButton.Text = FirebaseService.Instance?.Initials ?? "S";

    }
    protected override void OnAppearing()
    {
        base.OnAppearing();

        string name = FirebaseService.Instance?.Name ?? "";
        string first = name.Split(' ', StringSplitOptions.RemoveEmptyEntries).FirstOrDefault() ?? "Student";
        GreetingLabel.Text = $"Hi, {first}";
    }

    private void UpdateHomeDate()
    {
        HomeDateLabel.Text = DateTime.Now
            .ToString("dddd, MMMM d", CultureInfo.GetCultureInfo("en-US"))
            .ToUpperInvariant();
    }

    private async void OnEmergencyClicked(object sender, EventArgs e)
    {
        await Shell.Current.GoToAsync(nameof(ReportIncidentPage));
    }

    private async void OnFirstAidClicked(object sender, EventArgs e)
    {
        await Shell.Current.GoToAsync(nameof(FirstAidPage));
    }

    private async void OnMyReportsClicked(object sender, EventArgs e)
    {
        await Shell.Current.GoToAsync(nameof(MyReportsPage));
    }

    private async void OnContactsClicked(object sender, EventArgs e)
    {
        await Shell.Current.GoToAsync("//studentTabs/contacts");
    }

    private async void OnProfileClicked(object sender, EventArgs e)
    {
        await ProfilePageNavigation.OpenAsync(this);
    }

    private void OnHomeTabClicked(object sender, EventArgs e)
    {
        // Home is already open; this is the selected tab.
    }

    private async void OnFirstAidTabClicked(object sender, EventArgs e)
    {
        await Shell.Current.GoToAsync(nameof(FirstAidPage));
    }

    private async void OnHistoryTabClicked(object sender, EventArgs e)
    {
        await Shell.Current.GoToAsync(nameof(MyReportsPage));
    }

    private async void OnContactsTabClicked(object sender, EventArgs e)
    {
        await Shell.Current.GoToAsync("//studentTabs/contacts");
    }

}