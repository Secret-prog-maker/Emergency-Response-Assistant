using Microsoft.Maui.Controls.Shapes;
using Microsoft.Maui.Layouts;
using System.Globalization;

namespace ERA;

public partial class StaffDashboardPage : ContentPage
{
    private static readonly string[] IncidentStatuses =
    {
        "New", "Acknowledged", "Responding", "Assistance provided", "Resolved", "Closed"
    };

    private static readonly (string Key, string Title)[] NurseTabs =
    {
        ("alerts", "Live Alerts"),
        ("students", "Student Info"),
        ("history", "History & Logs")
    };

    private static readonly (string Key, string Title)[] SecurityTabs =
    {
        ("alerts", "Live Alerts"),
        ("history", "History & Logs")
    };

    private static readonly string[] StatusMeaning =
    {
        "Newly submitted report",
        "Staff received the report",
        "Responder is handling the incident",
        "Initial assistance has been provided",
        "Incident has been addressed",
        "Report has been finalized"
    };

    private static readonly string[] ReferralOptions =
    {
        "None, returned to class",
        "Clinic rest & observation",
        "Parent/Guardian pickup advised",
        "External hospital / physician referral required"
    };

    private static readonly string[] Buildings =
    {
        "Main / STI Academic Building",
        "Gymnasium",
        "Parking Area",
        "Other / Not sure"
    };

    private readonly StaffDemoAccount _staffAccount;
    private readonly MedicalRecordDialog _medicalRecordDialog;
    private string _activeTab = "alerts";
    private string _alertFilter = "all";
    private string _studentProgramType = "all";
    private string _studentProgramFilter = "all";
    private IncidentReportRecord? _selectedReport;
    private StaffStudentRecord? _activeStudentProfile;
    private StaffProfessorRecord? _activeProfessorProfile;
    private int _toastVersion;
    private bool _editingMedicalRecord;

    public StaffDashboardPage()
        : this(expectedRole: null)
    {
    }

    protected StaffDashboardPage(string? expectedRole)
    {
        _staffAccount = StaffDemoAccount.Current ?? StaffDemoAccount.Default;
        if (expectedRole is not null
            && !string.Equals(_staffAccount.Role, expectedRole, StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException(
                $"The {GetType().Name} requires the '{expectedRole}' role, but the current account is '{_staffAccount.Role}'.");
        }
        if (string.Equals(_staffAccount.Role, "Administrator", StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException("Administrators must open AdministratorDashboardPage.");
        }
        InitializeComponent();
        _medicalRecordDialog = new MedicalRecordDialog();
        _medicalRecordDialog.RecordSaved += (_, _) => RenderActiveTab();
        if (Content is Grid pageRoot)
        {
            Grid.SetRow(_medicalRecordDialog, 0);
            Grid.SetRowSpan(_medicalRecordDialog, Math.Max(1, pageRoot.RowDefinitions.Count));
            Grid.SetColumn(_medicalRecordDialog, 0);
            Grid.SetColumnSpan(_medicalRecordDialog, Math.Max(1, pageRoot.ColumnDefinitions.Count));
            pageRoot.Children.Add(_medicalRecordDialog);
        }
        else
        {
            throw new InvalidOperationException("Medical record dialog requires the dashboard root Grid.");
        }
    }

    protected override void OnAppearing()
    {
        base.OnAppearing();
        FirebaseService.ReportReceived -= OnRemoteReportReceived;
        FirebaseService.ReportReceived += OnRemoteReportReceived;
        FirebaseService.StatusChanged -= OnRemoteReportReceived;
        FirebaseService.StatusChanged += OnRemoteReportReceived;
        UpdateSessionHeader();
        BuildPortalTabs();
        RenderActiveTab();
    }

    protected override void OnDisappearing()
    {
        base.OnDisappearing();
        FirebaseService.ReportReceived -= OnRemoteReportReceived;
        FirebaseService.StatusChanged -= OnRemoteReportReceived;
    }

    private void OnRemoteReportReceived()
    {
        MainThread.BeginInvokeOnMainThread(RefreshPortal);
    }

    private void UpdateSessionHeader()
    {
        PortalEyebrowLabel.Text = $"{_staffAccount.Department.ToUpperInvariant()} • {_staffAccount.Role.ToUpperInvariant()}";
        StaffSessionLabel.Text = $"Prototype session: {_staffAccount.Name} ({_staffAccount.Role})";
    }

    private IReadOnlyList<(string Key, string Title)> GetAllowedTabs()
    {
        return _staffAccount.Role switch
        {
            "School Nurse" => NurseTabs,
            "Campus Security" => SecurityTabs,
            _ => SecurityTabs
        };
    }

    private List<IncidentReportRecord> GetRoleScopedReports()
    {
        IEnumerable<IncidentReportRecord> reports = PrototypeReportStore.Reports;
        if (_staffAccount.Role == "School Nurse")
        {
            reports = reports.Where(report => !string.Equals(report.Category, "Security concern", StringComparison.OrdinalIgnoreCase));
        }
        else if (_staffAccount.Role == "Campus Security")
        {
            reports = reports.Where(report => !string.Equals(report.Category, "Medical emergency", StringComparison.OrdinalIgnoreCase));
        }
        return reports.ToList();
    }

    private List<IncidentReportRecord> GetRoleLiveAlertReports()
    {
        List<IncidentReportRecord> reports = GetRoleScopedReports();
        if (_staffAccount.Role == "Campus Security")
        {
            reports = reports
                .Where(report => string.Equals(report.Category, "Security concern", StringComparison.OrdinalIgnoreCase))
                .ToList();
        }
        return reports.Where(report => !report.IsCancelled
            && !string.Equals(report.Status, "Closed", StringComparison.OrdinalIgnoreCase)
            && !string.Equals(report.Status, "Resolved", StringComparison.OrdinalIgnoreCase)).ToList();
    }

    private void BuildPortalTabs()
    {
        EnsureAllowedActiveTab();
        PortalTabsHost.Children.Clear();
        int newAlertCount = GetRoleLiveAlertReports().Count(report => report.CanAcknowledge);

        foreach ((string key, string title) in GetAllowedTabs())
        {
            var tabButton = new Button
            {
                Text = title,
                HeightRequest = 44,
                MinimumHeightRequest = 44,
                Padding = new Thickness(14, 7),
                CornerRadius = 10,
                BorderWidth = 1.5,
                FontSize = 13,
                FontAttributes = FontAttributes.Bold,
                HorizontalOptions = LayoutOptions.Start,
                VerticalOptions = LayoutOptions.Center,
                BackgroundColor = key == _activeTab ? Color.FromArgb("#232F3E") : Colors.White,
                BorderColor = key == _activeTab ? Color.FromArgb("#232F3E") : Color.FromArgb("#D5D9D9"),
                TextColor = key == _activeTab ? Colors.White : Color.FromArgb("#232F3E")
            };
            AutomationProperties.SetName(tabButton, key == "alerts" && newAlertCount > 0
                ? $"{title}, {newAlertCount} new alerts"
                : title);
            tabButton.Clicked += (_, _) => SwitchTab(key);

            var tabGrid = new Grid { HorizontalOptions = LayoutOptions.Start, VerticalOptions = LayoutOptions.Center };
            tabGrid.Children.Add(tabButton);
            if (key == _activeTab)
            {
                tabGrid.Children.Add(new BoxView
                {
                    HeightRequest = 3,
                    Margin = new Thickness(10, 0, 10, 3),
                    HorizontalOptions = LayoutOptions.Fill,
                    VerticalOptions = LayoutOptions.End,
                    BackgroundColor = Color.FromArgb("#FF9900"),
                    InputTransparent = true
                });
            }
            if (key == "alerts" && newAlertCount > 0)
            {
                Border badge = CreateAlertBadge(newAlertCount, new Thickness(0, -4, -4, 0));
                badge.HorizontalOptions = LayoutOptions.End;
                badge.VerticalOptions = LayoutOptions.Start;
                tabGrid.Children.Add(badge);
            }
            PortalTabsHost.Children.Add(tabGrid);
        }
    }

    private static Border CreateAlertBadge(int count, Thickness margin)
    {
        var badge = new Border
        {
            Padding = new Thickness(5, 1),
            Margin = margin,
            BackgroundColor = Color.FromArgb("#FF9900"),
            Stroke = new SolidColorBrush(Color.FromArgb("#232F3E")),
            StrokeThickness = 1,
            InputTransparent = true,
            Content = new Label
            {
                Text = count.ToString(CultureInfo.InvariantCulture),
                FontSize = 10,
                FontAttributes = FontAttributes.Bold,
                TextColor = Color.FromArgb("#232F3E"),
                HorizontalTextAlignment = TextAlignment.Center,
                VerticalTextAlignment = TextAlignment.Center
            }
        };
        badge.StrokeShape = new RoundRectangle { CornerRadius = 8 };
        return badge;
    }

    private void SwitchTab(string tabKey)
    {
        if (!GetAllowedTabs().Any(tab => tab.Key == tabKey))
            return;
        _activeTab = tabKey;
        BuildPortalTabs();
        RenderActiveTab();
        if (tabKey == "students") _ = RefreshStudentsAsync();
    }

    private async Task RefreshStudentsAsync()
    {
        try
        {
            if (FirebaseService.Instance != null)
                await FirebaseService.Instance.LoadStudentsAsync();
            if (_activeTab == "students")
                RenderActiveTab();
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine(ex.Message);
        }
    }

    private void EnsureAllowedActiveTab()
    {
        if (!GetAllowedTabs().Any(tab => tab.Key == _activeTab))
            _activeTab = "alerts";
    }

    private void RenderActiveTab()
    {
        EnsureAllowedActiveTab();
        UpdateSessionHeader();
        PortalHeadingLabel.Text = _activeTab switch
        {
            "students" => "Student Information Management",
            "professors" => "Professor Information",
            "history" => "History & Emergency Logs",
            _ => "Emergency Alert Dashboard"
        };

        PortalContentHost.Content = _activeTab switch
        {
            "students" => BuildStudentsPane(),
            "professors" => BuildProfessorsPane(),
            "history" => BuildHistoryPane(),
            _ => BuildAlertsPane()
        };
    }

    // ------------------------------------------------------------
    // Live alerts, role-specific statistics, filters, and queue cards
    // ------------------------------------------------------------
    private View BuildAlertsPane()
    {
        List<IncidentReportRecord> reports = GetRoleLiveAlertReports();
        int newCount = reports.Count(report => report.CanAcknowledge);
        int activeCount = reports.Count(report => report.IsOpen);
        int medicalCount = reports.Count(report => report.Category == "Medical emergency");
        int accidentCount = reports.Count(report => report.Category == "Accident");
        int securityCount = reports.Count(report => report.Category == "Security concern");
        int urgentCount = reports.Count(report => report.Priority.Contains("High Priority", StringComparison.OrdinalIgnoreCase));

        var content = CreatePaneStack();
        content.Children.Add(CreateSectionHeading("Live alerts", "Review the local incident queue and acknowledge or manage sample reports."));
        (string Label, int Value)[] metrics = _staffAccount.Role switch
        {
            "School Nurse" => new[]
            {
                ("New Unacknowledged", newCount), ("Active Clinic Alerts", activeCount),
                ("Medical Emergencies", medicalCount), ("Injury / Accident Reports", accidentCount)
            },
            "Campus Security" => new[]
            {
                ("New Security Alerts", newCount), ("Open Security Cases", activeCount),
                ("Security Concerns", securityCount), ("High Priority", urgentCount)
            },
            _ => new[]
            {
                ("New Unacknowledged", newCount), ("Active Open Alerts", activeCount),
                ("Medical Emergencies", medicalCount), ("Security Reports", securityCount)
            }
        };
        content.Children.Add(BuildMetricGrid(metrics, highlightFirst: newCount > 0));
        content.Children.Add(CreateLabel("Filter alerts", 13, Color.FromArgb("#565959"), FontAttributes.Bold));
        content.Children.Add(BuildAlertFilters());

        List<IncidentReportRecord> filtered = reports.Where(MatchesAlertFilter).ToList();
        if (filtered.Count == 0)
        {
            string emptyMessage = reports.Count == 0 && _staffAccount.Role == "Campus Security"
                ? "No live alerts are routed to Campus Security. Only reports submitted as Security concern appear in this queue."
                : reports.Count == 0
                    ? "There are no sample alerts for this staff role."
                    : "No alerts match the selected filter.";
            content.Children.Add(CreateNoticeCard(emptyMessage));
            return content;
        }

        var reportList = new VerticalStackLayout { Spacing = 0 };
        BindableLayout.SetItemTemplate(reportList, (DataTemplate)Resources["IncidentCardTemplate"]);
        BindableLayout.SetItemsSource(reportList, filtered);
        content.Children.Add(reportList);
        return content;
    }

    private View BuildAlertFilters()
    {
        (string Key, string Title)[] filters = _staffAccount.Role switch
        {
            "School Nurse" => new[]
            {
                ("all", "All Health & Injury Alerts"), ("Medical emergency", "+ Medical Emergencies"),
                ("Accident", "Accidents"), ("active", "Unresolved Only")
            },
            "Campus Security" => new[]
            {
                ("all", "All Security Concerns"), ("Security concern", "Security Concern Type"),
                ("active", "Unresolved Only")
            },
            _ => new[]
            {
                ("all", "All Incoming"), ("Medical emergency", "+ Medical Emergencies"),
                ("Security concern", "Security Concerns"), ("Accident", "Accidents"),
                ("active", "Unresolved Only")
            }
        };

        if (!filters.Any(filter => filter.Key == _alertFilter))
            _alertFilter = "all";

        var row = CreateWrappingButtonRow();
        foreach ((string key, string title) in filters)
        {
            var chip = new Button
            {
                Text = title,
                HeightRequest = 44,
                MinimumHeightRequest = 44,
                Padding = new Thickness(13, 6),
                CornerRadius = 22,
                BorderWidth = 1.5,
                FontSize = 12,
                FontAttributes = FontAttributes.Bold,
                BackgroundColor = key == _alertFilter ? Color.FromArgb("#FF9900") : Colors.White,
                BorderColor = key == _alertFilter ? Color.FromArgb("#232F3E") : Color.FromArgb("#D5D9D9"),
                TextColor = Color.FromArgb("#232F3E")
            };
            chip.Clicked += (_, _) => { _alertFilter = key; RenderActiveTab(); };
            AddWrappingButton(row, chip);
        }
        return row;
    }

    private bool MatchesAlertFilter(IncidentReportRecord report)
    {
        if (_alertFilter == "all") return true;
        if (_alertFilter == "active") return report.IsOpen;
        return string.Equals(report.Category, _alertFilter, StringComparison.OrdinalIgnoreCase);
    }

    private void OnAcknowledgeClicked(object sender, EventArgs e)
    {
        if (sender is not Button button || button.BindingContext is not IncidentReportRecord report || !report.CanAcknowledge)
            return;
        AcknowledgeReport(report);
        RefreshPortal();
        ShowToast($"Incident {report.Id} acknowledged.");
    }

    private void AcknowledgeReport(IncidentReportRecord report)
    {
        report.Status = "Acknowledged";
        report.Stage = 1;
        report.AcknowledgedBy = _staffAccount.Name;
        if (report.AssignedResponder == "Unassigned")
            report.AssignedResponder = _staffAccount.Name;
        AddTimeline(report, $"Receipt acknowledged by {_staffAccount.Name} ({_staffAccount.Role}).");
        _ = FirebaseService.Instance?.PushStatusAsync(report);
    }

    private void OnManageIncidentClicked(object sender, EventArgs e)
    {
        if (sender is Button button && button.BindingContext is IncidentReportRecord report)
            ShowIncidentDetails(report);
    }

    // ------------------------------------------------------------
    // Incident management modal: assignment, status, attachments,
    // role-specific response notes, nurse log, and response timeline.
    // ------------------------------------------------------------
    private void ShowIncidentDetails(IncidentReportRecord report)
    {
        if (!GetRoleScopedReports().Any(item => item.Id == report.Id))
            return;

        _selectedReport = report;
        _editingMedicalRecord = false;
        IncidentOverlayTitle.Text = $"{report.Title} ({report.Priority})";
        IncidentOverlayReference.Text = $"INCIDENT #{report.Id} • {report.TimeText.ToUpperInvariant()}";
        IncidentStudentLabel.Text = $"{report.StudentName} ({report.StudentId})";
        IncidentLocationLabel.Text = report.HasRoom ? $"{report.Building} • {report.Room}" : report.Building;
        IncidentPriorityLabel.Text = $"{report.Category} • {report.Priority} • {report.Status}";
        IncidentDetailsLabel.Text = report.Details;
        IncidentAssignedLabel.Text = $"Assigned responder: {report.AssignedResponder}";

        StaffStudentRecord? student = StaffPortalStore.Students.FirstOrDefault(item => item.StudentId == report.StudentId);
        IncidentStudentProfileLabel.Text = student is null
            ? "Program / grade and emergency contact: not listed in the prototype."
            : $"Program: {student.Program} • Emergency Contact: {student.GuardianName} ({student.GuardianPhone})";
        _ = AppendHealthSummaryAsync(report);

        IncidentManagementHost.Content = BuildIncidentManagement(report);
        IncidentRoleContentHost.Content = BuildIncidentRoleContent(report);
        BuildIncidentTimeline(report);
        IncidentOverlay.IsVisible = true;
    }

    private View BuildIncidentManagement(IncidentReportRecord report)
    {
        var layout = new VerticalStackLayout { Spacing = 11 };
        var card = CreatePaneCard(new VerticalStackLayout { Spacing = 10 });
        var body = (VerticalStackLayout)card.Content;
        body.Children.Add(CreateLabel("Incident management and status progression", 14.5, Color.FromArgb("#232F3E"), FontAttributes.Bold));
        if (report.IsCancelled)
        {
            body.Children.Add(CreateNoticeCard("This report was cancelled by the student before a responder started. It remains in history for reference.", success: true));
            layout.Children.Add(card);
            return layout;
        }

        List<string> responders = StaffDemoAccount.DemoAccounts
.Where(account => account.IsActive
    && account.Id.Contains('@')
    && !(_staffAccount.Role == "School Nurse" && account.Role == "Campus Security"))
            .Select(account => account.Name)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();
        responders.Insert(0, "Unassigned");
        responders.Add(_staffAccount.Role == "Campus Security" ? "Campus Security Patrol" : "Clinic Response Team");
        var responderPicker = new Picker
        {
            Title = "Assign responder",
            ItemsSource = responders,
            SelectedItem = responders.Contains(report.AssignedResponder) ? report.AssignedResponder : "Unassigned",
            HeightRequest = 48,
            BackgroundColor = Color.FromArgb("#F7F9FA"),
            TextColor = Color.FromArgb("#232F3E")
        };
        AutomationProperties.SetName(responderPicker, "Assign incident responder");
        responderPicker.SelectedIndexChanged += (_, _) =>
        {
            if (responderPicker.SelectedItem is string value && report.AssignedResponder != value)
            {
                report.AssignedResponder = value;
                AddTimeline(report, $"Assigned responder set to {value} by {_staffAccount.Name}.");
                ShowIncidentDetails(report);
                RefreshPortal();
                ShowToast($"Assigned {report.Id} to {value}.");
            }
        };
        body.Children.Add(CreateField("Assign Responder", responderPicker));

        if (string.IsNullOrWhiteSpace(report.AcknowledgedBy))
        {
            var acknowledge = CreateButton("Acknowledge Receipt of Report", primary: true);
            acknowledge.Clicked += (_, _) =>
            {
                AcknowledgeReport(report);
                RefreshPortal();
                ShowIncidentDetails(report);
                ShowToast($"Incident {report.Id} acknowledged.");
            };
            body.Children.Add(acknowledge);
        }
        else
        {
            body.Children.Add(CreateNoticeCard($"Receipt acknowledged by {report.AcknowledgedBy}.", success: true));
        }

        body.Children.Add(CreateLabel("Update Incident Status (updates student-facing progress)", 12.5, Color.FromArgb("#232F3E"), FontAttributes.Bold));
        var statusRow = new FlexLayout { Wrap = FlexWrap.Wrap, Direction = FlexDirection.Row, AlignItems = FlexAlignItems.Center };
        for (int index = 0; index < IncidentStatuses.Length; index++)
        {
            string status = IncidentStatuses[index];
            var chip = new Button
            {
                Text = status,
                HeightRequest = 42,
                MinimumHeightRequest = 42,
                Margin = new Thickness(0, 0, 6, 6),
                Padding = new Thickness(11, 5),
                CornerRadius = 18,
                BorderWidth = 1.3,
                FontSize = 11.5,
                FontAttributes = FontAttributes.Bold,
                BackgroundColor = report.Status == status ? Color.FromArgb("#FF9900") : Colors.White,
                BorderColor = report.Status == status ? Color.FromArgb("#232F3E") : Color.FromArgb("#D5D9D9"),
                TextColor = Color.FromArgb("#232F3E")
            };
            chip.Clicked += (_, _) =>
            {
                SetReportStatus(report, status);
                RefreshPortal();
                ShowIncidentDetails(report);
                ShowToast($"{report.Id} status updated to {status}.");
            };
            AutomationProperties.SetName(chip, $"Set status {status}. {StatusMeaning[index]}.");
            statusRow.Children.Add(chip);
        }
        body.Children.Add(statusRow);
        body.Children.Add(CreateLabel($"Current status meaning: {StatusMeaning[Array.IndexOf(IncidentStatuses, report.Status)]}", 11.5, Color.FromArgb("#565959")));
        layout.Children.Add(card);
        return layout;
    }

    private View BuildIncidentRoleContent(IncidentReportRecord report)
    {
        var stack = new VerticalStackLayout { Spacing = 11 };
        stack.Children.Add(BuildPhotoSection(report));

        if (!report.IsCancelled && (_staffAccount.Role is "School Nurse" or "Campus Security"))
            stack.Children.Add(BuildResponseDocumentation(report));

        if (!report.IsCancelled && _staffAccount.Role == "School Nurse")
            stack.Children.Add(BuildNurseLogSection(report));

        return stack;
    }

    private View BuildPhotoSection(IncidentReportRecord report)
    {
        var body = new VerticalStackLayout { Spacing = 8 };
        body.Children.Add(CreateLabel("Photo and attachment viewer", 14.5, Color.FromArgb("#232F3E"), FontAttributes.Bold));
        if (!report.HasPhoto)
        {
            body.Children.Add(CreateLabel("No optional photo attached by student.", 12.5, Color.FromArgb("#565959")));
        }
        else
        {
            body.Children.Add(CreateLabel($"Attachment: {report.PhotoFileName}", 12, Color.FromArgb("#565959")));
            var viewButton = CreateButton("View attached incident photo", primary: false);
            viewButton.Clicked += async (_, _) => await OpenPhotoAsync(report);
            body.Children.Add(viewButton);
        }
        return CreatePaneCard(body);
    }

    private async Task OpenPhotoAsync(IncidentReportRecord report)
    {
        if (string.IsNullOrWhiteSpace(report.PhotoFilePath)
    && !string.IsNullOrEmpty(report.FirebaseKey)
    && FirebaseService.Instance != null)
        {
            try
            {
                byte[]? bytes = await FirebaseService.Instance.GetPhotoAsync(report.FirebaseKey);
                if (bytes != null)
                {
                    string path = System.IO.Path.Combine(FileSystem.CacheDirectory, $"report_{report.FirebaseKey}.jpg");
                    await File.WriteAllBytesAsync(path, bytes);
                    report.PhotoFilePath = path;
                }
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine(ex.Message);
            }
        }

        if (!string.IsNullOrWhiteSpace(report.PhotoFilePath) && File.Exists(report.PhotoFilePath))
        {
            IncidentPhotoImage.Source = ImageSource.FromFile(report.PhotoFilePath);
            IncidentPhotoCaption.Text = $"Student attachment • {report.PhotoFileName}";
            PhotoOverlay.IsVisible = true;
            return;
        }
        if (string.Equals(report.PhotoFileName, "sample-hazard.svg", StringComparison.OrdinalIgnoreCase))
        {
            IncidentPhotoImage.Source = ImageSource.FromFile("sample-hazard.svg");
            IncidentPhotoCaption.Text = "Gymnasium Bleacher Entrance • Wet Floor Hazard";
            PhotoOverlay.IsVisible = true;
            return;
        }
        await DisplayAlertAsync(
            "Attachment preview unavailable",
            $"The attachment {report.PhotoFileName} is listed, but its cached image is unavailable. This prototype stores uploads locally only.",
            "OK");
    }

    private View BuildResponseDocumentation(IncidentReportRecord report)
    {
        bool nurse = _staffAccount.Role == "School Nurse";
        IncidentResponseDocumentation notes = nurse ? report.NurseResponseDocumentation : report.SecurityResponseDocumentation;
        var body = new VerticalStackLayout { Spacing = 8 };
        body.Children.Add(CreateLabel(nurse ? "Nurse response documentation" : "Campus safety documentation", 14.5, Color.FromArgb("#232F3E"), FontAttributes.Bold));
        body.Children.Add(CreateLabel(nurse
            ? "Record acknowledgement, assistance provided, and what remains to resolve the incident."
            : "Record non-medical safety actions, acknowledgement, and what remains to resolve the incident.", 12, Color.FromArgb("#565959")));

        var acknowledgement = CreateEditor(notes.AcknowledgementReason, "Why was this report acknowledged?", 74);
        var assistance = CreateEditor(notes.AssistanceProvided, nurse ? "Assistance provided" : "Non-medical actions / assistance provided", 86);
        var resolution = CreateEditor(notes.ResolutionNeeds, "Needs to resolve / follow up", 74);
        body.Children.Add(CreateField("Why was this report acknowledged?", acknowledgement));
        body.Children.Add(CreateField(nurse ? "Assistance provided" : "Non-medical actions / assistance provided", assistance));
        body.Children.Add(CreateField("Needs to resolve / follow up", resolution));
        var save = CreateButton("Save Response Documentation", primary: true);
        save.HorizontalOptions = LayoutOptions.Start;
        save.Clicked += (_, _) =>
        {
            notes.AcknowledgementReason = acknowledgement.Text?.Trim() ?? string.Empty;
            notes.AssistanceProvided = assistance.Text?.Trim() ?? string.Empty;
            notes.ResolutionNeeds = resolution.Text?.Trim() ?? string.Empty;
            AddTimeline(report, $"{(nurse ? "Nurse" : "Campus safety")} response documentation saved by {_staffAccount.Name}.");
            RefreshPortal();
            ShowIncidentDetails(report);
            ShowToast($"Response documentation saved for {report.Id}.");
        };
        body.Children.Add(save);
        return CreatePaneCard(body);
    }

    private View BuildNurseLogSection(IncidentReportRecord report)
    {
        var body = new VerticalStackLayout { Spacing = 8 };
        body.Children.Add(CreateLabel("Nurse emergency log", 14.5, Color.FromArgb("#232F3E"), FontAttributes.Bold));
        if (!_editingMedicalRecord)
        {
            if (report.MedicalRecord is null)
                body.Children.Add(CreateLabel("No emergency log has been saved for this incident yet.", 12.5, Color.FromArgb("#565959")));
            else
            {
                body.Children.Add(CreateLabel($"Saved under {report.Id} • {report.MedicalRecord.TimeProvided}", 12, Color.FromArgb("#565959"), FontAttributes.Bold));
                body.Children.Add(CreateLabel($"Student condition: {report.MedicalRecord.StudentCondition}", 12.5, Color.FromArgb("#37475A")));
                body.Children.Add(CreateLabel($"Assistance: {report.MedicalRecord.AssistanceGiven}", 12.5, Color.FromArgb("#37475A")));
                body.Children.Add(CreateLabel($"Follow-up: {report.MedicalRecord.ReferralNeeded}", 12.5, Color.FromArgb("#37475A")));
            }
            var edit = CreateButton(report.MedicalRecord is null ? "Document Assistance" : "Edit Emergency Log", primary: true);
            edit.HorizontalOptions = LayoutOptions.Start;
            edit.Clicked += (_, _) => { _editingMedicalRecord = true; IncidentRoleContentHost.Content = BuildIncidentRoleContent(report); };
            body.Children.Add(edit);
        }
        else
        {
            IncidentMedicalRecord record = report.MedicalRecord ?? new IncidentMedicalRecord
            {
                TimeProvided = DateTime.Now.ToString("h:mm tt", CultureInfo.GetCultureInfo("en-US")),
                ReferralNeeded = ReferralOptions[0]
            };
            var time = CreateEntry(record.TimeProvided, "e.g. 10:25 AM");
            var condition = CreateEntry(record.StudentCondition, "Briefly document observed condition");
            var assistance = CreateEditor(record.AssistanceGiven, "Document care provided by the school nurse...", 90);
            var referral = new Picker
            {
                Title = "Further attention / external referral",
                ItemsSource = ReferralOptions.ToList(),
                SelectedItem = ReferralOptions.Contains(record.ReferralNeeded) ? record.ReferralNeeded : ReferralOptions[0],
                HeightRequest = 48,
                BackgroundColor = Color.FromArgb("#F7F9FA"),
                TextColor = Color.FromArgb("#232F3E")
            };
            body.Children.Add(CreateField("Time Assistance Provided", time));
            body.Children.Add(CreateField("General Condition of Student", condition));
            body.Children.Add(CreateField("Assistance / Treatment Provided", assistance));
            body.Children.Add(CreateField("Further Attention / External Referral", referral));
            var actions = CreateWrappingButtonRow();
            var cancel = CreateButton("Cancel", primary: false);
            cancel.Clicked += (_, _) => { _editingMedicalRecord = false; IncidentRoleContentHost.Content = BuildIncidentRoleContent(report); };
            var save = CreateButton("Save Emergency Log", primary: true);
            save.Clicked += (_, _) =>
            {
                report.MedicalRecord = new IncidentMedicalRecord
                {
                    TimeProvided = string.IsNullOrWhiteSpace(time.Text) ? DateTime.Now.ToString("h:mm tt", CultureInfo.GetCultureInfo("en-US")) : time.Text.Trim(),
                    StudentCondition = string.IsNullOrWhiteSpace(condition.Text) ? "Assessed at campus clinic." : condition.Text.Trim(),
                    AssistanceGiven = string.IsNullOrWhiteSpace(assistance.Text) ? "Initial nursing assessment & care provided." : assistance.Text.Trim(),
                    ReferralNeeded = referral.SelectedItem as string ?? ReferralOptions[0],
                    RecordedBy = _staffAccount.Name
                };
                if (report.Status is "New" or "Acknowledged" or "Responding")
                    SetReportStatus(report, "Assistance provided");
                AddTimeline(report, $"Emergency log saved under {report.Id} by {_staffAccount.Name} (Referral: {report.MedicalRecord.ReferralNeeded}).");
                _editingMedicalRecord = false;
                RefreshPortal();
                ShowIncidentDetails(report);
                ShowToast($"Emergency log saved under {report.Id}.");
            };
            AddWrappingButton(actions, cancel);
            AddWrappingButton(actions, save);
            body.Children.Add(actions);
        }
        body.Children.Add(CreateLabel("Clinical documentation is shown only for the School Nurse role in this prototype.", 11, Color.FromArgb("#565959")));
        return CreatePaneCard(body);
    }

    private void BuildIncidentTimeline(IncidentReportRecord report)
    {
        IncidentTimelineHost.Children.Clear();
        var card = CreatePaneCard(new VerticalStackLayout { Spacing = 8 });
        var body = (VerticalStackLayout)card.Content;
        body.Children.Add(CreateLabel("Incident response history", 14.5, Color.FromArgb("#232F3E"), FontAttributes.Bold));
        if (report.Timeline.Count == 0)
            body.Children.Add(CreateLabel("No response history has been recorded yet.", 12, Color.FromArgb("#565959")));
        foreach (IncidentTimelineEntry entry in report.Timeline)
        {
            var item = new Grid
            {
                ColumnDefinitions = new ColumnDefinitionCollection { new(GridLength.Auto), new(GridLength.Star) },
                ColumnSpacing = 10
            };
            item.Children.Add(new BoxView { WidthRequest = 3, BackgroundColor = Color.FromArgb("#D5D9D9"), VerticalOptions = LayoutOptions.Fill });
            Grid.SetColumn((BindableObject)item.Children[^1], 0);
            var text = new VerticalStackLayout { Spacing = 2 };
            text.Children.Add(CreateLabel(entry.Time, 11.5, Color.FromArgb("#232F3E"), FontAttributes.Bold));
            text.Children.Add(CreateLabel(entry.Text, 12, Color.FromArgb("#37475A")));
            Grid.SetColumn((BindableObject)text, 1);
            item.Children.Add(text);
            body.Children.Add(item);
        }
        IncidentTimelineHost.Children.Add(card);
    }

    private void AddTimeline(IncidentReportRecord report, string text)
    {
        string time = DateTime.Now.ToString("h:mm tt", CultureInfo.GetCultureInfo("en-US"));
        report.Timeline.Add(new IncidentTimelineEntry($"Today · {time}", text));
    }

    private void SetReportStatus(IncidentReportRecord report, string status)
    {
        report.Status = status;
        report.Stage = status switch
        {
            "Acknowledged" => 1,
            "Responding" => 2,
            "Assistance provided" => 2,
            "Resolved" => 3,
            "Closed" => 3,
            _ => 0
        };
        if (status != "New" && string.IsNullOrWhiteSpace(report.AcknowledgedBy))
            report.AcknowledgedBy = _staffAccount.Name;
        AddTimeline(report, $"Status updated to \"{status}\" ({StatusMeaning[Array.IndexOf(IncidentStatuses, status)]}) by {_staffAccount.Name}.");
        _ = FirebaseService.Instance?.PushStatusAsync(report);
    }

    private void OnCloseIncidentClicked(object sender, EventArgs e)
    {
        IncidentOverlay.IsVisible = false;
        _selectedReport = null;
        _editingMedicalRecord = false;
    }

    private void OnClosePhotoClicked(object sender, EventArgs e)
    {
        PhotoOverlay.IsVisible = false;
    }

    // ------------------------------------------------------------
    // Nurse-only student / professor directories and medical views
    // ------------------------------------------------------------
    private View BuildStudentsPane()
    {
        var content = CreatePaneStack();
        content.Children.Add(CreateSectionHeading("Students in campus records", "Search student records by name or number, or browse by course or strand."));
        var search = new SearchBar
        {
            Placeholder = "e.g. Franzen Mae Lagustan or 2026-01482...",
            HeightRequest = 48,
            BackgroundColor = Colors.White,
            TextColor = Color.FromArgb("#232F3E"),
            PlaceholderColor = Color.FromArgb("#565959")
        };
        AutomationProperties.SetName(search, "Search student records by name or student number");
        var programTypeButtons = CreateWrappingButtonRow();
        var allProgramsButton = CreateButton("All Programs", _studentProgramType == "all");
        var coursesButton = CreateButton("Courses", _studentProgramType == "course");
        var strandsButton = CreateButton("Strands", _studentProgramType == "strand");
        foreach (Button button in new[] { allProgramsButton, coursesButton, strandsButton })
        AddWrappingButton(programTypeButtons, button);
        var programPicker = new Picker { Title = "Choose a course or strand", HeightRequest = 48, BackgroundColor = Colors.White, TextColor = Color.FromArgb("#232F3E") };
        var programHint = CreateLabel("Choose Courses or Strands above to open a program dropdown, or keep All Programs selected.", 12, Color.FromArgb("#565959"));
        var programBrowserContent = new VerticalStackLayout { Spacing = 9 };
        programBrowserContent.Children.Add(CreateLabel("Browse Students by Course or Strand", 15, Color.FromArgb("#232F3E"), FontAttributes.Bold));
        programBrowserContent.Children.Add(programTypeButtons);
        programBrowserContent.Children.Add(programHint);
        var programFilterField = CreateField("Filter by course or strand", programPicker);
        programBrowserContent.Children.Add(programFilterField);
        var programBrowserCard = CreatePaneCard(programBrowserContent);
        var list = new VerticalStackLayout { Spacing = 8 };

        void UpdateProgramTypeButtons()
        {
            foreach ((Button button, string type) in new[]
            {
                (allProgramsButton, "all"), (coursesButton, "course"), (strandsButton, "strand")
            })
            {
                bool selected = _studentProgramType == type;
                button.BackgroundColor = Color.FromArgb(selected ? "#FF9900" : "#FFFFFF");
                button.BorderColor = Color.FromArgb(selected ? "#232F3E" : "#D5D9D9");
                button.TextColor = Color.FromArgb("#232F3E");
            }
        }

        void UpdateProgramPicker()
        {
            List<string> options = _studentProgramType switch
            {
                "course" => StaffPortalStore.StudentCourses.ToList(),
                "strand" => StaffPortalStore.StudentStrands.ToList(),
                _ => new List<string>()
            };
            options.Insert(0, _studentProgramType == "course" ? "All Courses" : "All Strands");
            programPicker.ItemsSource = options;
            programPicker.SelectedIndex = 0;
            programFilterField.IsVisible = _studentProgramType != "all";
            programHint.IsVisible = _studentProgramType == "all";
            programHint.Text = _studentProgramType == "course"
                ? "Choose one course or keep All Courses selected."
                : _studentProgramType == "strand"
                    ? "Choose one strand or keep All Strands selected."
                    : "Choose Courses or Strands above to open a program dropdown, or keep All Programs selected.";
            UpdateProgramTypeButtons();
            _studentProgramFilter = "all";
        }

        void RenderStudents()
        {
            list.Children.Clear();
            string query = (search.Text ?? string.Empty).Trim();
            IEnumerable<StaffStudentRecord> matches = StaffPortalStore.Students.Where(student => student.Active);
            if (_studentProgramType != "all")
                matches = matches.Where(student => student.ProgramType == _studentProgramType);
            if (_studentProgramFilter != "all")
                matches = matches.Where(student => student.Program == _studentProgramFilter);
            if (!string.IsNullOrWhiteSpace(query))
                matches = matches.Where(student => student.Name.Contains(query, StringComparison.OrdinalIgnoreCase)
                    || student.StudentId.Contains(query, StringComparison.OrdinalIgnoreCase)
                    || student.Program.Contains(query, StringComparison.OrdinalIgnoreCase));
            List<StaffStudentRecord> results = matches.OrderBy(student => student.Program).ThenBy(student => student.Name).ToList();
            if (results.Count == 0)
            {
                list.Children.Add(CreateNoticeCard("No current students match this search or course/strand filter."));
                return;
            }

            foreach (IGrouping<string, StaffStudentRecord> group in results.GroupBy(student => student.Program))
            {
                list.Children.Add(CreateSectionHeading(group.Key, string.Empty));
                foreach (StaffStudentRecord student in group)
                {
                    List<IncidentReportRecord> linked = GetRoleScopedReports().Where(report => report.StudentId == student.StudentId).ToList();
                    var details = new VerticalStackLayout { Spacing = 4 };
                    details.Children.Add(CreateLabel(student.Name, 16, Color.FromArgb("#232F3E"), FontAttributes.Bold));
                    details.Children.Add(CreateLabel($"Student Number: {student.StudentId} • {(student.ProgramType == "course" ? "Course" : "Strand")}", 12, Color.FromArgb("#37475A"), FontAttributes.Bold));
                    details.Children.Add(CreateLabel(student.Program, 12.5, Color.FromArgb("#565959")));
                    details.Children.Add(CreateLabel($"{linked.Count} linked report{(linked.Count == 1 ? string.Empty : "s")}", 12, Color.FromArgb("#565959")));
                    var actions = CreateWrappingButtonRow();
                    var more = CreateButton("More Info", primary: false);
                    more.Clicked += (_, _) => _medicalRecordDialog.ShowStudent(student);
                    AddWrappingButton(actions, more);
                    var health = CreateButton("Health Profile", primary: false);
                    health.Clicked += async (_, _) => await ShowHealthProfileAsync(student.StudentId, student.Name);
                    AddWrappingButton(actions, health);
                    details.Children.Add(actions);
                    foreach (IncidentReportRecord report in linked)
                    {
                        var reportButton = CreateButton($"{report.Id} • {report.Title} ({report.Status})", primary: false);
                        reportButton.HorizontalOptions = LayoutOptions.Start;
                        reportButton.Clicked += (_, _) => ShowIncidentDetails(report);
                        details.Children.Add(reportButton);
                    }
                    list.Children.Add(CreatePaneCard(details));
                }
            }
        }

        void SelectProgramType(string type)
        {
            _studentProgramType = type;
            _studentProgramFilter = "all";
            UpdateProgramPicker();
            RenderStudents();
        }

        allProgramsButton.Clicked += (_, _) => SelectProgramType("all");
        coursesButton.Clicked += (_, _) => SelectProgramType("course");
        strandsButton.Clicked += (_, _) => SelectProgramType("strand");
        programPicker.SelectedIndexChanged += (_, _) =>
        {
            string? selected = programPicker.SelectedItem as string;
            _studentProgramFilter = selected is null || selected.StartsWith("All ", StringComparison.Ordinal) ? "all" : selected;
            RenderStudents();
        };
        search.TextChanged += (_, _) => RenderStudents();
        UpdateProgramPicker();
        RenderStudents();

        var searchCardContent = new VerticalStackLayout { Spacing = 7 };
        searchCardContent.Children.Add(CreateLabel("Search Student Records (Name or Student Number)", 12.5, Color.FromArgb("#232F3E"), FontAttributes.Bold));
        searchCardContent.Children.Add(search);
        content.Children.Add(CreatePaneCard(searchCardContent));
        content.Children.Add(programBrowserCard);
        content.Children.Add(list);
        return content;
    }

    private View BuildProfessorsPane()
    {
        var content = CreatePaneStack();
        content.Children.Add(CreateSectionHeading("Current Professors", "Search professor records. Clinical information is visible to the School Nurse role only."));
        var search = new SearchBar
        {
            Placeholder = "Search by professor name, faculty ID, or course...",
            HeightRequest = 48,
            BackgroundColor = Colors.White,
            TextColor = Color.FromArgb("#232F3E"),
            PlaceholderColor = Color.FromArgb("#565959")
        };
        var list = new VerticalStackLayout { Spacing = 10 };
        void Render()
        {
            list.Children.Clear();
            string query = (search.Text ?? string.Empty).Trim();
            List<StaffProfessorRecord> results = StaffPortalStore.Professors
                .Where(professor => professor.Active && (string.IsNullOrWhiteSpace(query)
                    || professor.Name.Contains(query, StringComparison.OrdinalIgnoreCase)
                    || professor.ProfessorId.Contains(query, StringComparison.OrdinalIgnoreCase)
                    || professor.Title.Contains(query, StringComparison.OrdinalIgnoreCase)
                    || professor.Department.Contains(query, StringComparison.OrdinalIgnoreCase)
                    || professor.CoursesTaught.Contains(query, StringComparison.OrdinalIgnoreCase)))
                .OrderBy(professor => professor.Name)
                .ToList();
            if (results.Count == 0)
            {
                list.Children.Add(CreateNoticeCard("No current professor records match this search. Current professors added in the Admin Campus Directory will appear here."));
                return;
            }
            foreach (StaffProfessorRecord professor in results)
            {
                var body = new VerticalStackLayout { Spacing = 4 };
                body.Children.Add(CreateLabel(professor.Name, 16, Color.FromArgb("#232F3E"), FontAttributes.Bold));
                body.Children.Add(CreateLabel($"Faculty ID: {professor.ProfessorId} • {professor.Title}", 12, Color.FromArgb("#37475A"), FontAttributes.Bold));
                body.Children.Add(CreateLabel($"Department: {professor.Department}", 12, Color.FromArgb("#565959")));
                body.Children.Add(CreateLabel($"Courses taught: {EmptyAsNotListed(professor.CoursesTaught)}", 12, Color.FromArgb("#565959")));
                var actions = CreateWrappingButtonRow();
                var more = CreateButton("More Info", primary: false);
                more.Clicked += (_, _) => _medicalRecordDialog.ShowProfessor(professor);
                AddWrappingButton(actions, more);
                body.Children.Add(actions);
                content.Children.Add(CreatePaneCard(body));
            }
        }
        search.TextChanged += (_, _) => Render();
        Render();
        content.Children.Add(CreateField("Search Current Professors (Name or Faculty ID)", search));
        content.Children.Add(list);
        return content;
    }

    // ------------------------------------------------------------
    // History and emergency logs with role-specific filter options
    // ------------------------------------------------------------
    private View BuildHistoryPane()
    {
        var content = CreatePaneStack();
        string guidance = _staffAccount.Role switch
        {
            "School Nurse" => "Review health and injury reports here. The School Nurse can add or update the emergency log for each visible incident.",
            _ => "Review permitted non-medical safety incidents here. Clinical information is not available to Campus Security."
        };
        content.Children.Add(CreateSectionHeading("History & Emergency Logs", guidance));
        var filterGrid = new Grid { ColumnSpacing = 9, RowSpacing = 7 };
        var date = CreatePicker("Date", new[] { "All Dates", "Today", "This Week", "This Month" });
        var building = CreatePicker("Building or area", new[] { "All Buildings / Areas" }.Concat(Buildings).ToArray());
        string[] types = _staffAccount.Role switch
        {
            "School Nurse" => new[] { "All Incident Types", "Medical emergency", "Accident", "Other" },
            "Campus Security" => new[] { "All Incident Types", "Security concern", "Accident", "Other" },
            _ => new[] { "All Incident Types", "Medical emergency", "Security concern", "Accident", "Other" }
        };
        var type = CreatePicker("Incident type", types);
        var status = CreatePicker("Status", new[] { "All Statuses" }.Concat(IncidentStatuses).Append("Cancelled").ToArray());
        View[] filterControls = { date, building, type, status };
        int configuredFilterColumns = 0;
        void ConfigureHistoryFilters()
        {
            int columns = filterGrid.Width >= 800 ? 4 : filterGrid.Width >= 520 ? 2 : 1;
            if (columns == configuredFilterColumns)
                return;
            configuredFilterColumns = columns;
            filterGrid.Children.Clear();
            filterGrid.ColumnDefinitions.Clear();
            filterGrid.RowDefinitions.Clear();
            for (int index = 0; index < columns; index++)
                filterGrid.ColumnDefinitions.Add(new ColumnDefinition(GridLength.Star));
            for (int index = 0; index < (filterControls.Length + columns - 1) / columns; index++)
                filterGrid.RowDefinitions.Add(new RowDefinition(GridLength.Auto));
            for (int index = 0; index < filterControls.Length; index++)
            {
                Grid.SetColumn((BindableObject)filterControls[index], index % columns);
                Grid.SetRow((BindableObject)filterControls[index], index / columns);
                filterGrid.Children.Add(filterControls[index]);
            }
        }
        filterGrid.SizeChanged += (_, _) => ConfigureHistoryFilters();
        ConfigureHistoryFilters();
        content.Children.Add(CreatePaneCard(filterGrid));
        var count = CreateLabel(string.Empty, 13, Color.FromArgb("#565959"), FontAttributes.Bold);
        content.Children.Add(count);
        var list = new VerticalStackLayout { Spacing = 10 };
        void Render()
        {
            List<IncidentReportRecord> scoped = GetRoleScopedReports()
            .Where(report => report.Status is "Resolved" or "Closed" or "Cancelled").ToList();
            string dateValue = date.SelectedIndex switch { 1 => "Today", 2 => "This week", 3 => "This month", _ => "all" };
            string buildingValue = building.SelectedIndex > 0 ? building.SelectedItem as string ?? "all" : "all";
            string typeValue = type.SelectedIndex > 0 ? type.SelectedItem as string ?? "all" : "all";
            string statusValue = status.SelectedIndex > 0 ? status.SelectedItem as string ?? "all" : "all";
            List<IncidentReportRecord> filtered = scoped.Where(report =>
                (dateValue == "all" || string.Equals(report.DateGroup, dateValue, StringComparison.OrdinalIgnoreCase))
                && (buildingValue == "all" || report.Building == buildingValue)
                && (typeValue == "all" || report.Category == typeValue)
                && (statusValue == "all" || report.Status == statusValue)).ToList();
            count.Text = $"Showing {filtered.Count} of {scoped.Count} emergency log(s)";
            list.Children.Clear();
            if (filtered.Count == 0)
            {
                list.Children.Add(CreateNoticeCard("No emergency logs match the selected filters."));
                return;
            }
            foreach (IncidentReportRecord report in filtered)
                list.Children.Add(BuildHistoryCard(report));
        }
        date.SelectedIndexChanged += (_, _) => Render();
        building.SelectedIndexChanged += (_, _) => Render();
        type.SelectedIndexChanged += (_, _) => Render();
        status.SelectedIndexChanged += (_, _) => Render();
        Render();
        content.Children.Add(list);
        return content;
    }

    private View BuildHistoryCard(IncidentReportRecord report)
    {
        var body = new VerticalStackLayout { Spacing = 5 };
        body.Children.Add(CreateLabel($"{report.Id}: {report.Title}", 15, Color.FromArgb("#232F3E"), FontAttributes.Bold));
        body.Children.Add(CreateLabel($"{report.Category} • {report.DateGroup} • {report.Status}", 12, Color.FromArgb("#37475A"), FontAttributes.Bold));
        body.Children.Add(CreateLabel($"Student: {report.StudentName} ({report.StudentId})", 12, Color.FromArgb("#37475A")));
        body.Children.Add(CreateLabel($"Location: {report.Building}{(report.HasRoom ? " • " + report.Room : string.Empty)}", 12, Color.FromArgb("#565959")));
        body.Children.Add(CreateLabel($"Responder: {report.AssignedResponder} • Timeline events: {report.Timeline.Count}", 12, Color.FromArgb("#565959")));
        var actions = CreateWrappingButtonRow();
        if (_staffAccount.Role == "School Nurse")
        {
            var logButton = CreateButton(report.MedicalRecord is null ? "Document Assistance" : "Edit Emergency Log", primary: true);
            logButton.Clicked += (_, _) => ShowIncidentDetails(report);
            AddWrappingButton(actions, logButton);
        }
        var review = CreateButton("Review Emergency Log", primary: false);
        review.Clicked += (_, _) => ShowIncidentDetails(report);
        AddWrappingButton(actions, review);
        body.Children.Add(actions);
        return CreatePaneCard(body);
    }

    // ------------------------------------------------------------
    // Shared alert metrics
    // ------------------------------------------------------------
    private Grid BuildMetricGrid((string Label, int Value)[] metrics, bool highlightFirst = false, int percentageMetricIndex = -1)
    {
        var grid = new Grid { ColumnSpacing = 10, RowSpacing = 10 };
        grid.ColumnDefinitions.Add(new ColumnDefinition(GridLength.Star));
        grid.ColumnDefinitions.Add(new ColumnDefinition(GridLength.Star));
        for (int index = 0; index < (metrics.Length + 1) / 2; index++)
            grid.RowDefinitions.Add(new RowDefinition(GridLength.Auto));
        for (int index = 0; index < metrics.Length; index++)
        {
            var text = new VerticalStackLayout { Padding = new Thickness(13, 12), Spacing = 3 };
            string value = percentageMetricIndex == index ? $"{metrics[index].Value}%" : metrics[index].Value.ToString(CultureInfo.InvariantCulture);
            double size = metrics[index].Label == "Most Common Category" || metrics[index].Label == "Highest Incident Location" ? 17 : 25;
            text.Children.Add(CreateLabel(value, size, highlightFirst && index == 0 ? Color.FromArgb("#D32F2F") : Color.FromArgb("#232F3E"), FontAttributes.Bold));
            text.Children.Add(CreateLabel(metrics[index].Label, 11.5, Color.FromArgb("#565959"), FontAttributes.Bold));
            var card = CreatePaneCard(text);
            Grid.SetRow((BindableObject)card, index / 2);
            Grid.SetColumn((BindableObject)card, index % 2);
            grid.Children.Add(card);
        }
        return grid;
    }

    private VerticalStackLayout CreatePaneStack() => new() { Spacing = 13 };

    private static FlexLayout CreateWrappingButtonRow() => new()
    {
        Direction = FlexDirection.Row,
        Wrap = FlexWrap.Wrap,
        JustifyContent = FlexJustify.Start,
        AlignItems = FlexAlignItems.Center,
        Padding = new Thickness(0, 2)
    };

    private static void AddWrappingButton(FlexLayout row, Button button)
    {
        button.HorizontalOptions = LayoutOptions.Start;
        button.Margin = new Thickness(0, 0, 8, 4);
        row.Children.Add(button);
    }

    private View CreateSectionHeading(string title, string description)
    {
        var stack = new VerticalStackLayout { Spacing = 4, Margin = new Thickness(0, 0, 0, 2) };
        stack.Children.Add(CreateLabel(title, 19, Color.FromArgb("#232F3E"), FontAttributes.Bold));
        if (!string.IsNullOrWhiteSpace(description))
            stack.Children.Add(CreateLabel(description, 12.5, Color.FromArgb("#565959")));
        return stack;
    }

    private static Label CreateLabel(string text, double fontSize, Color color, FontAttributes attributes = FontAttributes.None)
    {
        return new Label
        {
            Text = text,
            FontSize = fontSize,
            TextColor = color,
            FontAttributes = attributes,
            LineBreakMode = LineBreakMode.WordWrap
        };
    }

    private static string EmptyAsNotListed(string? value) => string.IsNullOrWhiteSpace(value) ? "Not listed" : value;

    private Border CreatePaneCard(View content)
    {
        return new Border
        {
            Padding = new Thickness(15),
            BackgroundColor = Colors.White,
            Stroke = new SolidColorBrush(Color.FromArgb("#D5D9D9")),
            StrokeThickness = 1,
            StrokeShape = new RoundRectangle { CornerRadius = 14 },
            Shadow = new Shadow { Brush = Color.FromArgb("#232F3E"), Offset = new Point(0, 2), Radius = 10, Opacity = 0.07f },
            Content = content
        };
    }

    private View CreateNoticeCard(string text, bool success = false)
    {
        return new Border
        {
            Padding = new Thickness(12, 10),
            BackgroundColor = success ? Color.FromArgb("#D4EDDA") : Color.FromArgb("#F7F9FA"),
            Stroke = new SolidColorBrush(success ? Color.FromArgb("#93C5A2") : Color.FromArgb("#D5D9D9")),
            StrokeThickness = 1,
            StrokeShape = new RoundRectangle { CornerRadius = 10 },
            Content = CreateLabel(text, 12.5, success ? Color.FromArgb("#155724") : Color.FromArgb("#37475A"), success ? FontAttributes.Bold : FontAttributes.None)
        };
    }

    private static Button CreateButton(string text, bool primary)
    {
        return new Button
        {
            Text = text,
            HeightRequest = primary ? 48 : 44,
            MinimumHeightRequest = primary ? 48 : 44,
            Padding = new Thickness(12, 6),
            CornerRadius = primary ? 10 : 8,
            BorderWidth = 1,
            BackgroundColor = Color.FromArgb(primary ? "#FF9900" : "#FFFFFF"),
            BorderColor = Color.FromArgb(primary ? "#E08600" : "#D5D9D9"),
            TextColor = Color.FromArgb("#232F3E"),
            FontSize = 12.5,
            FontAttributes = FontAttributes.Bold
        };
    }

    private static Entry CreateEntry(string? initialValue, string placeholder)
    {
        return new Entry
        {
            Text = initialValue,
            Placeholder = placeholder,
            HeightRequest = 48,
            Margin = new Thickness(0),
            BackgroundColor = Color.FromArgb("#F7F9FA"),
            TextColor = Color.FromArgb("#232F3E"),
            PlaceholderColor = Color.FromArgb("#565959"),
            FontSize = 14
        };
    }

    private static Editor CreateEditor(string? initialValue, string placeholder, double height)
    {
        return new Editor
        {
            Text = initialValue,
            Placeholder = placeholder,
            HeightRequest = height,
            AutoSize = EditorAutoSizeOption.TextChanges,
            BackgroundColor = Color.FromArgb("#F7F9FA"),
            TextColor = Color.FromArgb("#232F3E"),
            PlaceholderColor = Color.FromArgb("#565959"),
            FontSize = 13
        };
    }

    private static View CreateField(string label, View control)
    {
        var stack = new VerticalStackLayout { Spacing = 4 };
        AutomationProperties.SetName(control, label);
        stack.Children.Add(CreateLabel(label, 12.5, Color.FromArgb("#232F3E"), FontAttributes.Bold));
        stack.Children.Add(control);
        return stack;
    }

    private static Picker CreatePicker(string title, IEnumerable<string> items)
    {
        var picker = new Picker
        {
            Title = title,
            ItemsSource = items.ToList(),
            SelectedIndex = 0,
            HeightRequest = 46,
            BackgroundColor = Colors.White,
            TextColor = Color.FromArgb("#232F3E")
        };
        AutomationProperties.SetName(picker, title);
        return picker;
    }

    private void RefreshPortal()
    {
        BuildPortalTabs();
        RenderActiveTab();
    }

    private async void ShowToast(string message)
    {
        int version = ++_toastVersion;
        PortalToastLabel.Text = message;
        PortalToast.IsVisible = true;
        await Task.Delay(2600);
        if (version == _toastVersion)
            PortalToast.IsVisible = false;
    }

    private async void OnLogoutClicked(object sender, EventArgs e)
    {
        IncidentOverlay.IsVisible = false;
        PhotoOverlay.IsVisible = false;
        StaffDemoAccount.Current = null;
        if (Shell.Current is not null && Shell.Current.Navigation.ModalStack.Count > 0)
            await Shell.Current.Navigation.PopModalAsync();
        else if (Navigation.ModalStack.Count > 0)
            await Navigation.PopModalAsync();
    }
    private async Task ShowHealthProfileAsync(string studentId, string name)
    {
        try
        {
            var p = await FirebaseService.Instance!.GetHealthProfileAsync(studentId);
            if (p == null)
            {
                await DisplayAlertAsync(name, "This student has not filled out a health profile.", "OK");
                return;
            }
            static string Show(string v) => string.IsNullOrWhiteSpace(v) ? "Not provided" : v;
            await DisplayAlertAsync($"Health profile: {name}",
                $"Blood type: {Show(p.BloodType)}\n" +
                $"Allergies: {Show(p.Allergies)}\n" +
                $"Conditions: {Show(p.Conditions)}\n" +
                $"Medication: {Show(p.Medications)}\n" +
                $"Emergency contact: {Show(p.GuardianName)} {p.GuardianPhone}", "OK");
        }
        catch (Exception ex)
        {
            await DisplayAlertAsync("Could not load profile", ex.Message, "OK");
        }
    }

    private async Task AppendHealthSummaryAsync(IncidentReportRecord report)
    {
        try
        {
            var p = await FirebaseService.Instance!.GetHealthProfileAsync(report.StudentId);
            if (p == null || _selectedReport != report) return;
            static string Show(string v) => string.IsNullOrWhiteSpace(v) ? "not provided" : v;
            IncidentStudentProfileLabel.Text +=
                $"\nBlood type: {Show(p.BloodType)} • Allergies: {Show(p.Allergies)} • Conditions: {Show(p.Conditions)}";
        }
        catch { }
    }
}