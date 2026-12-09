namespace ERA;

public partial class SplashAnimationPage : ContentPage
{
    private bool _delayStarted;
    private bool _navigationInProgress;
    public SplashAnimationPage()
    {
        InitializeComponent();
    }
    protected override void OnAppearing()
    {
        base.OnAppearing();

        if (_delayStarted || _navigationInProgress)
            return;

        _delayStarted = true;
        _ = NavigateAfterDelayAsync();
    }

    private async Task NavigateAfterDelayAsync()
    {
        // Matches the 2.7-second splash sequence in index.html.
        await Task.Delay(TimeSpan.FromMilliseconds(2700));
        await NavigateToLoginAsync();
    }

    private async void OnSkipClicked(object sender, EventArgs e)
    {
        await NavigateToLoginAsync();
    }

    private async Task NavigateToLoginAsync()
    {
        if (_navigationInProgress)
            return;

        _navigationInProgress = true;

        try
        {
            // AppShell.xaml must contain a ShellContent with Route="LoginPage".
            await Shell.Current.GoToAsync("//login");
        }
        catch (Exception)
        {
            _navigationInProgress = false;
            _delayStarted = false;

            await DisplayAlertAsync(
                "Sign-in unavailable",
                "The LoginPage route could not be opened. Check the LoginPage ShellContent route in AppShell.xaml.",
                "OK");
        }
    }
}