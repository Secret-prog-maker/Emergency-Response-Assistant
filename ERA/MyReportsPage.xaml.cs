namespace ERA;


public partial class MyReportsPage : ContentPage
{
    IncidentReportRecord? _openReport;
    public MyReportsPage()
	{
		InitializeComponent();
        ProfileButton.Text = FirebaseService.Instance?.Initials ?? "S";
    }

    protected override void OnAppearing()
    {
        FirebaseService.StatusChanged -= OnStatusChanged;
        FirebaseService.StatusChanged += OnStatusChanged;
        base.OnAppearing();
        RefreshReports();
    }
    void OnStatusChanged() => MainThread.BeginInvokeOnMainThread(() =>
    {
        RefreshReports();
        if (_openReport != null && ReportOverlay.IsVisible)
            ShowReportDetails(_openReport);
    });

    protected override void OnDisappearing()
    {
        base.OnDisappearing();
        FirebaseService.StatusChanged -= OnStatusChanged;
    }

    private void RefreshReports()
    {
        var reports = PrototypeReportStore.GetReportsForCurrentStudent();
        BindableLayout.SetItemsSource(ReportsList, null);
        BindableLayout.SetItemsSource(ReportsList, reports.ToList());
        NoReportsLabel.IsVisible = reports.Count == 0;
    }

    private async void OnCancelReportClicked(object sender, EventArgs e)
    {
        if (sender is not Button button || button.BindingContext is not IncidentReportRecord report)
            return;

        if (!report.CanStudentCancel)
        {
            await DisplayAlertAsync(
                "Cancellation unavailable",
                "A report can only be cancelled before a responder starts working on it.",
                "OK");
            RefreshReports();
            return;
        }

        bool confirmed = await DisplayAlertAsync(
            "Cancel campus alert?",
            $"Cancel report {report.Id}? It will remain in My Reports marked as cancelled.",
            "Cancel report",
            "Keep report");
        if (!confirmed)
            return;

        if (!PrototypeReportStore.TryCancelReportForCurrentStudent(report.Id))
        {
            await DisplayAlertAsync(
                "Report could not be cancelled",
                "The report may already have been received by a responder. It has not been removed.",
                "OK");
            RefreshReports();
            return;
        }

        RefreshReports();

        try
        {
            await FirebaseService.Instance!.PushStatusAsync(report);
        }
        catch (Exception ex)
        {
            await DisplayAlertAsync("Cancel not sent",
                "The report was cancelled here, but the nurse could not be notified.\n" + ex.Message, "OK");
        }
    }

    private void OnReportTapped(object sender, EventArgs e)
    {
        if (sender is Button button && button.BindingContext is IncidentReportRecord report)
        {
            ShowReportDetails(report);
        }
    }

    private void ShowReportDetails(IncidentReportRecord report)
    {
        _openReport = report;
        DetailTitleLabel.Text = report.Title;
        DetailReferenceLabel.Text = $"Reference {report.Id} • {report.DotTimeText}";
        DetailMiniTitleLabel.Text = report.Title;
        DetailIdLabel.Text = report.Id;
        DetailBuildingLabel.Text = report.Building;
        DetailRoomLabel.Text = report.Room;
        DetailRoomLabel.IsVisible = report.HasRoom;
        DetailStatusLabel.Text = report.StatusBadge;
        DetailLocationLabel.Text = report.HasRoom
            ? $"{report.Building} • {report.Room}"
            : report.Building;

        bool isCancelled = report.IsCancelled;
        ProgressLabel0.Text = isCancelled ? "Cancelled" : "Submitted";
        ReportProgressBar.Progress = isCancelled ? 0 : Math.Clamp(report.Stage / 3.0, 0.0, 1.0);
        SetProgressStep(ProgressDot0, ProgressLabel0, report.Stage >= 0);
        SetProgressStep(ProgressDot1, ProgressLabel1, !isCancelled && report.Stage >= 1);
        SetProgressStep(ProgressDot2, ProgressLabel2, !isCancelled && report.Stage >= 2);
        SetProgressStep(ProgressDot3, ProgressLabel3, !isCancelled && report.Stage >= 3);

        ReportOverlay.IsVisible = true;
    }

    private static void SetProgressStep(Border dot, Label label, bool isDone)
    {
        Color fill = Color.FromArgb(isDone ? "#FF9900" : "#D5D9D9");
        Color outline = Color.FromArgb(isDone ? "#232F3E" : "#D5D9D9");
        dot.BackgroundColor = fill;
        dot.Stroke = new SolidColorBrush(outline);
        label.TextColor = isDone ? Color.FromArgb("#232F3E") : Color.FromArgb("#565959");
        label.FontAttributes = isDone ? FontAttributes.Bold : FontAttributes.None;
    }

    private void OnCloseReportClicked(object sender, EventArgs e)
    {
        _openReport = null;
        ReportOverlay.IsVisible = false;
    }

    private async void OnProfileClicked(object sender, EventArgs e)
    {
        await ProfilePageNavigation.OpenAsync(this);
    }

    private async void OnHomeTabClicked(object sender, EventArgs e)
    {
        await Shell.Current.GoToAsync(nameof(HomePage));
    }

    private async void OnFirstAidTabClicked(object sender, EventArgs e)
    {
        await Shell.Current.GoToAsync(nameof(FirstAidPage));
    }

    private void OnHistoryTabClicked(object sender, EventArgs e)
    {

    }

    private async void OnContactsTabClicked(object sender, EventArgs e)
    {
        await Shell.Current.GoToAsync("//studentTabs/contacts");
    }
}