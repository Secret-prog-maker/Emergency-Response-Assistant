using Microsoft.Maui.Controls.Shapes;
using Microsoft.Maui.Layouts;
using System.Globalization;

namespace ERA;

public partial class AdministratorDashboardPage : ContentPage
{
    private static readonly string[] IncidentStatuses =
    {
        "New", "Acknowledged", "Responding", "Assistance provided", "Resolved", "Closed"
    };

    private static readonly (string Key, string Title)[] NurseTabs =
    {
        ("alerts", "Live Alerts"),
        ("students", "Student Info"),
        ("professors", "Professor Info"),
        ("history", "History & Logs")
    };

    private static readonly (string Key, string Title)[] AdministratorTabs =
    {
        ("alerts", "Live Alerts"),
        ("history", "History & Logs"),
        ("analytics", "Analytics"),
        ("contacts", "School Contacts"),
        ("directory", "Campus Directory"),
        ("staff", "Staff Accounts")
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
    private string _activeTab = "analytics";
    private string _alertFilter = "all";
    private string _editingContactId = string.Empty;
    private string _editingStaffId = string.Empty;
    private string _directoryType = "student";
    private string _directoryStatus = "active";
    private string _directoryQuery = string.Empty;
    private string _editingDirectoryId = string.Empty;
    private string _editingDirectoryType = string.Empty;
    private string _studentProgramType = "all";
    private string _studentProgramFilter = "all";
    private IncidentReportRecord? _selectedReport;
    private StaffStudentRecord? _activeStudentProfile;
    private StaffProfessorRecord? _activeProfessorProfile;
    private int _toastVersion;
    private bool _editingMedicalRecord;

    public AdministratorDashboardPage()
    {
        _staffAccount = StaffDemoAccount.Current ?? StaffDemoAccount.Default;
        if (!string.Equals(_staffAccount.Role, "Administrator", StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException(
                $"AdministratorDashboardPage requires the Administrator role, but the current account is '{_staffAccount.Role}'.");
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
        ConfigureRoleWorkspace();
    }
    protected override void OnAppearing()
    {
        base.OnAppearing();
        ConfigureRoleWorkspace();
        UpdateSessionHeader();
        BuildPortalTabs();
        RenderActiveTab();
    }

    private void ConfigureRoleWorkspace()
    {
        AdminConsoleBanner.IsVisible = true;
        StaffPortalContentStack.Padding = new Thickness(16, 14, 16, 24);
        StaffPortalContentStack.Spacing = 12;
        AdminDrawerOverlay.IsVisible = false;
    }

    private void UpdateSessionHeader()
    {
        if (_staffAccount.Role == "Administrator")
        {
            PortalEyebrowLabel.Text = "SCHOOL ADMINISTRATION • PROTOTYPE";
            StaffSessionLabel.Text = $"Administrator session: {_staffAccount.Name}";
        }
        else
        {
            PortalEyebrowLabel.Text = $"{_staffAccount.Department.ToUpperInvariant()} • {_staffAccount.Role.ToUpperInvariant()}";
            StaffSessionLabel.Text = $"Prototype session: {_staffAccount.Name} ({_staffAccount.Role})";
        }
    }

    private IReadOnlyList<(string Key, string Title)> GetAllowedTabs()
    {
        return _staffAccount.Role switch
        {
            "School Nurse" => NurseTabs,
            "Administrator" => AdministratorTabs,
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
        return reports.Where(report => !report.IsCancelled).ToList();
    }

    private void BuildPortalTabs()
    {
        EnsureAllowedActiveTab();
        PortalAdminTabsHost.Children.Clear();
        int newAlertCount = GetRoleLiveAlertReports().Count(report => report.CanAcknowledge);

        foreach ((string key, string title) in GetAllowedTabs())
        {
            bool selected = key == _activeTab;
            var tabButton = new Button
            {
                Text = title,
                HeightRequest = 46,
                MinimumHeightRequest = 46,
                Padding = new Thickness(10, 6),
                CornerRadius = 9,
                BorderWidth = selected ? 1 : 0,
                FontSize = 12.5,
                FontAttributes = FontAttributes.Bold,
                HorizontalOptions = LayoutOptions.Fill,
                VerticalOptions = LayoutOptions.Center,
                BackgroundColor = selected ? Color.FromArgb("#37475A") : Colors.Transparent,
                BorderColor = selected ? Color.FromArgb("#FF9900") : Colors.Transparent,
                TextColor = Colors.White
            };
            AutomationProperties.SetName(tabButton, key == "alerts" && newAlertCount > 0
                ? $"{title}, {newAlertCount} new alerts"
                : title);
            tabButton.Clicked += (_, _) => SwitchTab(key);

            var item = new Grid
            {
                ColumnDefinitions = new ColumnDefinitionCollection
                {
                    new(new GridLength(4)), new(GridLength.Star), new(GridLength.Auto)
                },
                ColumnSpacing = 4,
                HeightRequest = 46,
                HorizontalOptions = LayoutOptions.Fill
            };
            item.Children.Add(new BoxView
            {
                BackgroundColor = selected ? Color.FromArgb("#FF9900") : Colors.Transparent,
                VerticalOptions = LayoutOptions.Fill,
                InputTransparent = true
            });
            Grid.SetColumn(tabButton, 1);
            item.Children.Add(tabButton);
            if (key == "alerts" && newAlertCount > 0)
            {
                Border badge = CreateAlertBadge(newAlertCount, new Thickness(0, 0, 8, 0));
                badge.VerticalOptions = LayoutOptions.Center;
                Grid.SetColumn(badge, 2);
                item.Children.Add(badge);
            }
            PortalAdminTabsHost.Children.Add(item);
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
        AdminDrawerOverlay.IsVisible = false;
        BuildPortalTabs();
        RenderActiveTab();
    }

    private void OnAdminMenuClicked(object sender, EventArgs e)
    {
        AdminDrawerOverlay.IsVisible = !AdminDrawerOverlay.IsVisible;
    }

    private void OnCloseAdminMenuClicked(object sender, EventArgs e)
    {
        AdminDrawerOverlay.IsVisible = false;
    }

    private void OnAdminDrawerBackdropTapped(object sender, TappedEventArgs e)
    {
        AdminDrawerOverlay.IsVisible = false;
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
            "analytics" => "Campus Reports & Safety Analytics",
            "contacts" => "Emergency Contact Management",
            "directory" => "Campus Directory Management",
            "staff" => "Staff & Account Management",
            _ => _staffAccount.Role == "Administrator" ? "Campus Operations" : "Emergency Alert Dashboard"
        };

        PortalContentHost.Content = _activeTab switch
        {
            "students" => BuildStudentsPane(),
            "professors" => BuildProfessorsPane(),
            "history" => BuildHistoryPane(),
            "analytics" => BuildAnalyticsPane(),
            "contacts" => BuildContactsPane(),
            "directory" => BuildDirectoryPane(),
            "staff" => BuildStaffAccountsPane(),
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
        else if (_staffAccount.Role == "Administrator" && report.MedicalRecord is not null)
            stack.Children.Add(BuildReadOnlyMedicalRecord(report));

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

    private View BuildReadOnlyMedicalRecord(IncidentReportRecord report)
    {
        IncidentMedicalRecord record = report.MedicalRecord!;
        var body = new VerticalStackLayout { Spacing = 5 };
        body.Children.Add(CreateLabel("Emergency log summary (read-only)", 14.5, Color.FromArgb("#232F3E"), FontAttributes.Bold));
        body.Children.Add(CreateLabel($"Time provided: {record.TimeProvided} • Nurse: {record.RecordedBy}", 12.5, Color.FromArgb("#37475A")));
        body.Children.Add(CreateLabel($"Condition: {record.StudentCondition}", 12.5, Color.FromArgb("#37475A")));
        body.Children.Add(CreateLabel($"Assistance: {record.AssistanceGiven}", 12.5, Color.FromArgb("#37475A")));
        body.Children.Add(CreateLabel($"Follow-up: {record.ReferralNeeded}", 12.5, Color.FromArgb("#37475A")));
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
            "Administrator" => "Review campus incidents and history here. Nurse emergency logs are read-only outside the School Nurse account.",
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
        var status = CreatePicker("Status", new[] { "All Statuses" }.Concat(IncidentStatuses).ToArray());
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
            List<IncidentReportRecord> scoped = GetRoleScopedReports();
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
        var details = new VerticalStackLayout { Spacing = 3, VerticalOptions = LayoutOptions.Center };
        details.Children.Add(CreateLabel($"{report.Id}  ·  {report.Title}", 13.5, Color.FromArgb("#232F3E"), FontAttributes.Bold));
        details.Children.Add(CreateLabel($"{report.Category}  ·  {report.DateGroup}  ·  {report.Status}", 10.5, Color.FromArgb("#37475A"), FontAttributes.Bold));
        details.Children.Add(CreateLabel($"{report.StudentName} ({report.StudentId})", 10.5, Color.FromArgb("#565959")));
        details.Children.Add(CreateLabel($"{report.Building}{(report.HasRoom ? " • " + report.Room : string.Empty)}", 10.5, Color.FromArgb("#565959")));
        details.Children.Add(CreateLabel($"Responder: {report.AssignedResponder}  ·  {report.Timeline.Count} timeline events", 10, Color.FromArgb("#565959")));
        var row = new Grid
        {
            ColumnDefinitions = new ColumnDefinitionCollection { new(new GridLength(3)), new(GridLength.Star), new(GridLength.Auto) },
            ColumnSpacing = 9
        };
        row.Children.Add(new BoxView { BackgroundColor = Color.FromArgb("#FF9900"), VerticalOptions = LayoutOptions.Fill });
        Grid.SetColumn(details, 1);
        row.Children.Add(details);
        var review = CreateButton("Open", primary: false);
        review.HeightRequest = 40;
        review.MinimumHeightRequest = 40;
        review.Clicked += (_, _) => ShowIncidentDetails(report);
        Grid.SetColumn(review, 2);
        row.Children.Add(review);
        return CreatePaneCard(row);
    }

    // ------------------------------------------------------------
    // Administrator analytics with period, category, and location bars
    // ------------------------------------------------------------
    private View BuildAnalyticsPane()
    {
        var content = CreatePaneStack();
        content.Children.Add(CreateSectionHeading("Campus Safety Analytics", "Summary calculated from the current in-memory incident sample."));
        var period = CreatePicker("Reporting period", new[] { "This Semester (All)", "Last 30 Days", "Last 7 Days", "Today" });
        var analytics = new VerticalStackLayout { Spacing = 12 };
        void Render()
        {
            analytics.Children.Clear();
            List<IncidentReportRecord> subset = GetAnalyticsReports(period.SelectedIndex);
            int total = subset.Count;
            int addressed = subset.Count(report => report.Status is "Resolved" or "Closed" or "Assistance provided");
            string[] categories = { "Medical emergency", "Accident", "Security concern", "Other" };
            string[] locations = Buildings;
            var categoryCounts = categories.Select(label => (Label: label, Value: subset.Count(report => report.Category == label))).OrderByDescending(item => item.Value).ToList();
            var locationCounts = locations.Select(label => (Label: label, Value: subset.Count(report => report.Building == label))).OrderByDescending(item => item.Value).ToList();
            string topCategory = categoryCounts.FirstOrDefault(item => item.Value > 0).Label ?? "N/A";
            string topLocation = locationCounts.FirstOrDefault(item => item.Value > 0).Label ?? "N/A";
            analytics.Children.Add(BuildReportGroupChart(subset));
            analytics.Children.Add(BuildAnalyticsMetricGrid(new[]
            {
                ("Total Reported Incidents", total.ToString(CultureInfo.InvariantCulture)),
                ("Addressed / Assisted Rate", $"{(total == 0 ? 0 : (int)Math.Round(addressed * 100.0 / total))}%"),
                ("Most Common Category", topCategory),
                ("Highest Incident Location", topLocation)
            }));
            var barGrid = new Grid { ColumnSpacing = 14, RowSpacing = 12 };
            View categoryPanel = BuildBarPanel("Incidents by Category", categoryCounts, total, false);
            View locationPanel = BuildBarPanel("Incidents by Building / Location", locationCounts, total, true);
            int configuredChartColumns = 0;
            void ConfigureAnalyticsCharts()
            {
                int columns = barGrid.Width >= 720 ? 2 : 1;
                if (columns == configuredChartColumns)
                    return;
                configuredChartColumns = columns;
                barGrid.Children.Clear();
                barGrid.ColumnDefinitions.Clear();
                barGrid.RowDefinitions.Clear();
                for (int index = 0; index < columns; index++)
                    barGrid.ColumnDefinitions.Add(new ColumnDefinition(GridLength.Star));
                for (int index = 0; index < 2 / columns; index++)
                    barGrid.RowDefinitions.Add(new RowDefinition(GridLength.Auto));
                View[] panels = { categoryPanel, locationPanel };
                for (int index = 0; index < panels.Length; index++)
                {
                    Grid.SetColumn((BindableObject)panels[index], index % columns);
                    Grid.SetRow((BindableObject)panels[index], index / columns);
                    barGrid.Children.Add(panels[index]);
                }
            }
            barGrid.SizeChanged += (_, _) => ConfigureAnalyticsCharts();
            ConfigureAnalyticsCharts();
            analytics.Children.Add(barGrid);
            analytics.Children.Add(CreateNoticeCard($"Campus Safety Insight: Highest report volume is concentrated in {topLocation} ({topCategory}). Counts are sample prototype data, not live campus statistics."));
            analytics.Children.Add(CreateSectionHeading("Recent activity", "Latest incidents from the selected reporting period."));
            foreach (IncidentReportRecord report in subset.Take(4))
                analytics.Children.Add(BuildHistoryCard(report));
        }
        period.SelectedIndexChanged += (_, _) => Render();
        Render();
        content.Children.Add(CreateField("Reporting period", period));
        content.Children.Add(analytics);
        return content;
    }

    private View BuildReportGroupChart(IReadOnlyList<IncidentReportRecord> reports)
    {
        var groups = new[]
        {
            (Label: "Today", Count: reports.Count(report => report.DateGroup == "Today")),
            (Label: "This week", Count: reports.Count(report => report.DateGroup == "This week")),
            (Label: "This month", Count: reports.Count(report => report.DateGroup == "This month"))
        };
        var body = new VerticalStackLayout { Spacing = 7 };
        body.Children.Add(CreateLabel("Incident activity", 13.5, Color.FromArgb("#232F3E"), FontAttributes.Bold));
        body.Children.Add(new GraphicsView
        {
            Drawable = new ReportTrendDrawable(groups.Select(group => group.Count).ToArray()),
            HeightRequest = 126,
            BackgroundColor = Colors.Transparent,
            HorizontalOptions = LayoutOptions.Fill
        });
        var labels = new Grid { ColumnSpacing = 4 };
        foreach (var group in groups)
        {
            labels.ColumnDefinitions.Add(new ColumnDefinition(GridLength.Star));
            var dayLabel = CreateLabel(group.Label, 9.5, Color.FromArgb("#565959"));
            dayLabel.HorizontalTextAlignment = TextAlignment.Center;
            Grid.SetColumn(dayLabel, labels.ColumnDefinitions.Count - 1);
            labels.Children.Add(dayLabel);
        }
        body.Children.Add(labels);
        body.Children.Add(CreateLabel("Sample report counts by stored date group.", 9.5, Color.FromArgb("#565959")));
        return CreatePaneCard(body);
    }

    private sealed class ReportTrendDrawable : IDrawable
    {
        private readonly int[] _values;

        public ReportTrendDrawable(int[] values) => _values = values;

        public void Draw(ICanvas canvas, RectF dirtyRect)
        {
            if (_values.Length < 2 || dirtyRect.Width <= 24 || dirtyRect.Height <= 24)
                return;

            float left = 10;
            float right = dirtyRect.Width - 10;
            float top = 10;
            float bottom = dirtyRect.Height - 12;
            canvas.StrokeColor = Color.FromArgb("#EAEDED");
            canvas.StrokeSize = 1;
            for (int line = 0; line < 4; line++)
            {
                float y = top + (bottom - top) * line / 3f;
                canvas.DrawLine(left, y, right, y);
            }

            int maximum = Math.Max(1, _values.Max());
            var points = new List<(float X, float Y)>();
            for (int i = 0; i < _values.Length; i++)
            {
                float x = left + (right - left) * i / (_values.Length - 1);
                float y = bottom - (bottom - top) * _values[i] / maximum;
                points.Add((x, y));
            }

            var area = new PathF();
            area.MoveTo(points[0].X, bottom);
            foreach ((float x, float y) in points)
                area.LineTo(x, y);
            area.LineTo(points[^1].X, bottom);
            area.Close();
            canvas.FillColor = Color.FromArgb("#33FF9900");
            canvas.FillPath(area);

            var linePath = new PathF();
            linePath.MoveTo(points[0].X, points[0].Y);
            foreach ((float x, float y) in points.Skip(1))
                linePath.LineTo(x, y);
            canvas.StrokeColor = Color.FromArgb("#FF9900");
            canvas.StrokeSize = 2.5f;
            canvas.DrawPath(linePath);
            canvas.FillColor = Color.FromArgb("#232F3E");
            foreach ((float x, float y) in points)
                canvas.FillCircle(x, y, 3.2f);
        }
    }

    private List<IncidentReportRecord> GetAnalyticsReports(int periodIndex)
    {
        return PrototypeReportStore.Reports.Where(report => periodIndex switch
        {
            1 => report.DateGroup is "Today" or "This week" or "This month", // Last 30 days (source prototype's local date groups)
            2 => report.DateGroup is "Today" or "This week",
            3 => report.DateGroup == "Today",
            _ => true
        }).ToList();
    }

    private Grid BuildAnalyticsMetricGrid((string Label, string Value)[] metrics)
    {
        var grid = new Grid { ColumnSpacing = 10, RowSpacing = 10 };
        grid.ColumnDefinitions.Add(new ColumnDefinition(GridLength.Star));
        grid.ColumnDefinitions.Add(new ColumnDefinition(GridLength.Star));
        for (int index = 0; index < (metrics.Length + 1) / 2; index++)
            grid.RowDefinitions.Add(new RowDefinition(GridLength.Auto));
        for (int index = 0; index < metrics.Length; index++)
        {
            double valueSize = index >= 2 ? 16 : 25;
            Border card = CreateAdminMetricCard(metrics[index].Value, metrics[index].Label, index, valueSize);
            Grid.SetRow(card, index / 2);
            Grid.SetColumn(card, index % 2);
            grid.Children.Add(card);
        }
        return grid;
    }

    private Border CreateAdminMetricCard(string value, string label, int index, double valueSize)
    {
        string[] backgrounds = { "#FF9900", "#232F3E", "#37475A", "#F7F9FA" };
        bool darkText = index is 0 or 3;
        Color foreground = Color.FromArgb(darkText ? "#232F3E" : "#FFFFFF");
        Color background = Color.FromArgb(backgrounds[index % backgrounds.Length]);
        var body = new VerticalStackLayout { Spacing = 4 };
        body.Children.Add(CreateLabel(value, valueSize, foreground, FontAttributes.Bold));
        body.Children.Add(CreateLabel(label, 11, foreground, FontAttributes.Bold));
        return new Border
        {
            Padding = new Thickness(13, 12),
            BackgroundColor = background,
            Stroke = new SolidColorBrush(Color.FromArgb(darkText && index == 3 ? "#D5D9D9" : backgrounds[index % backgrounds.Length])),
            StrokeThickness = 1,
            StrokeShape = new RoundRectangle { CornerRadius = 12 },
            Shadow = new Shadow { Brush = Color.FromArgb("#232F3E"), Offset = new Point(0, 2), Radius = 8, Opacity = 0.08f },
            Content = body
        };
    }

    private View BuildBarPanel(string title, IReadOnlyList<(string Label, int Value)> items, int total, bool orange)
    {
        var body = new VerticalStackLayout { Spacing = 9 };
        body.Children.Add(CreateLabel(title, 14.5, Color.FromArgb("#232F3E"), FontAttributes.Bold));
        foreach ((string label, int value) in items)
        {
            var line = new VerticalStackLayout { Spacing = 4 };
            int percent = total == 0 ? 0 : (int)Math.Round(value * 100.0 / total);
            var row = new Grid
            {
                ColumnDefinitions = new ColumnDefinitionCollection { new(GridLength.Star), new(GridLength.Auto) },
                ColumnSpacing = 6
            };
            var labelText = CreateLabel(label, 11.5, Color.FromArgb("#232F3E"), FontAttributes.Bold);
            var valueText = CreateLabel($"{value} ({percent}%)", 11.5, Color.FromArgb("#232F3E"), FontAttributes.Bold);
            Grid.SetColumn((BindableObject)valueText, 1);
            row.Children.Add(labelText);
            row.Children.Add(valueText);
            var progress = new ProgressBar
            {
                Progress = percent / 100.0,
                ProgressColor = Color.FromArgb(orange ? "#FF9900" : "#232F3E"),
                BackgroundColor = Color.FromArgb("#EAEDED"),
                HeightRequest = 10,
                HorizontalOptions = LayoutOptions.Fill
            };
            line.Children.Add(row);
            line.Children.Add(progress);
            body.Children.Add(line);
        }
        return CreatePaneCard(body);
    }

    // ------------------------------------------------------------
    // Administrator-only emergency contacts management
    // ------------------------------------------------------------
    private View BuildContactsPane()
    {
        var content = CreatePaneStack();
        content.Children.Add(CreateSectionHeading("Emergency Contact Management", "Changes update the student Contacts page in this local app session."));
        string? existingName = null, existingSubtitle = null, existingPhone = null, existingAvailability = null;
        if (!string.IsNullOrEmpty(_editingContactId))
        {
            SchoolContactRecord? existing = SchoolContactsStore.Contacts.FirstOrDefault(contact => contact.Id == _editingContactId);
            if (existing is not null)
            {
                existingName = existing.Name; existingSubtitle = existing.Subtitle; existingPhone = existing.Phone; existingAvailability = existing.Availability;
            }
        }
        var name = CreateEntry(existingName, "e.g. Campus Guidance Office");
        var subtitle = CreateEntry(existingSubtitle, "Department / role label");
        var phone = CreateEntry(existingPhone, "Phone / extension");
        var availability = CreateEntry(existingAvailability ?? "Mon–Fri • 8:00 AM – 5:00 PM", "Availability");
        var form = new VerticalStackLayout { Spacing = 8 };
        form.Children.Add(CreateLabel(string.IsNullOrEmpty(_editingContactId) ? "Add School Emergency Contact" : "Update School Emergency Contact", 15, Color.FromArgb("#232F3E"), FontAttributes.Bold));
        form.Children.Add(CreateField("Contact / Office Name", name));
        form.Children.Add(CreateField("Department / Role Label", subtitle));
        form.Children.Add(CreateField("Phone / Extension", phone));
        form.Children.Add(CreateField("Availability", availability));
        var actions = CreateWrappingButtonRow();
        var save = CreateButton(string.IsNullOrEmpty(_editingContactId) ? "+ Add Emergency Contact" : "Save Contact Changes", primary: true);
        save.Clicked += (_, _) =>
        {
            if (string.IsNullOrWhiteSpace(name.Text) || string.IsNullOrWhiteSpace(subtitle.Text) || string.IsNullOrWhiteSpace(phone.Text))
            {
                ShowToast("Enter a contact name, department, and phone number.");
                return;
            }
            string av = string.IsNullOrWhiteSpace(availability.Text) ? "Campus Hours" : availability.Text.Trim();
            if (string.IsNullOrEmpty(_editingContactId))
            {
                SchoolContactsStore.Contacts.Add(new SchoolContactRecord($"cnt-{DateTime.Now.Ticks}", name.Text.Trim(), subtitle.Text.Trim(), phone.Text.Trim(), av));
                ShowToast("New emergency contact added for this prototype session.");
            }
            else
            {
                int index = SchoolContactsStore.Contacts.FindIndex(contact => contact.Id == _editingContactId);
                if (index >= 0)
                    SchoolContactsStore.Contacts[index] = new SchoolContactRecord(_editingContactId, name.Text.Trim(), subtitle.Text.Trim(), phone.Text.Trim(), av);
                ShowToast("Emergency contact updated.");
            }
            _editingContactId = string.Empty;
            RenderActiveTab();
        };
        AddWrappingButton(actions, save);
        if (!string.IsNullOrEmpty(_editingContactId))
        {
            var cancel = CreateButton("Cancel", primary: false);
            cancel.Clicked += (_, _) => { _editingContactId = string.Empty; RenderActiveTab(); };
            AddWrappingButton(actions, cancel);
        }
        form.Children.Add(actions);
        form.Children.Add(CreateLabel("Local-only changes; nothing is sent to a server.", 11.5, Color.FromArgb("#565959")));
        content.Children.Add(CreatePaneCard(form));

        foreach (SchoolContactRecord contact in SchoolContactsStore.Contacts.ToList())
        {
            var card = new VerticalStackLayout { Spacing = 4 };
            card.Children.Add(CreateLabel(contact.Name, 15, Color.FromArgb("#232F3E"), FontAttributes.Bold));
            card.Children.Add(CreateLabel(contact.Subtitle, 12, Color.FromArgb("#565959")));
            card.Children.Add(CreateLabel(contact.Phone, 13, Color.FromArgb("#37475A"), FontAttributes.Bold));
            card.Children.Add(CreateLabel($"Availability: {contact.Availability}", 12, Color.FromArgb("#565959")));
            var buttons = CreateWrappingButtonRow();
            var edit = CreateButton("Edit", primary: false);
            edit.Clicked += (_, _) => { _editingContactId = contact.Id; RenderActiveTab(); };
            AddWrappingButton(buttons, edit);
            if (SchoolContactsStore.Contacts.Count > 1)
            {
                var remove = CreateButton("Remove", primary: false);
                remove.Clicked += async (_, _) =>
                {
                    bool confirm = await DisplayAlertAsync("Remove contact", $"Remove {contact.Name} from this prototype contact list?", "Remove", "Cancel");
                    if (!confirm) return;
                    SchoolContactsStore.Contacts.Remove(contact);
                    RenderActiveTab();
                    ShowToast("Contact removed.");
                };
                AddWrappingButton(buttons, remove);
            }
            card.Children.Add(buttons);
            content.Children.Add(CreatePaneCard(card));
        }
        return content;
    }

    // ------------------------------------------------------------
    // Administrator-only current / archived student and professor roster
    // ------------------------------------------------------------
    private View BuildDirectoryPane()
    {
        var content = CreatePaneStack();
        content.Children.Add(CreateSectionHeading("Campus Directory", "Manage current student enrollment and professor employment records. Clinical and emergency-contact details are Nurse-only."));
        var typeButtons = CreateWrappingButtonRow();
        var studentType = CreateButton("Students", _directoryType == "student");
        studentType.Clicked += (_, _) => { _directoryType = "student"; _editingDirectoryType = string.Empty; _editingDirectoryId = string.Empty; RenderActiveTab(); };
        var professorType = CreateButton("Professors", _directoryType == "professor");
        professorType.Clicked += (_, _) => { _directoryType = "professor"; _editingDirectoryType = string.Empty; _editingDirectoryId = string.Empty; RenderActiveTab(); };
        AddWrappingButton(typeButtons, studentType); AddWrappingButton(typeButtons, professorType);
        content.Children.Add(typeButtons);
        var statusButtons = CreateWrappingButtonRow();
        var currentButton = CreateButton("Current", _directoryStatus == "active");
        currentButton.Clicked += (_, _) => { _directoryStatus = "active"; _editingDirectoryType = string.Empty; _editingDirectoryId = string.Empty; RenderActiveTab(); };
        var archivedButton = CreateButton("Archived", _directoryStatus == "archived");
        archivedButton.Clicked += (_, _) => { _directoryStatus = "archived"; _editingDirectoryType = string.Empty; _editingDirectoryId = string.Empty; RenderActiveTab(); };
        AddWrappingButton(statusButtons, currentButton); AddWrappingButton(statusButtons, archivedButton);
        content.Children.Add(statusButtons);
        var search = new SearchBar
        {
            Placeholder = "Search by name, ID, course, strand, or department...",
            Text = _directoryQuery,
            HeightRequest = 48,
            BackgroundColor = Colors.White,
            TextColor = Color.FromArgb("#232F3E"),
            PlaceholderColor = Color.FromArgb("#565959")
        };
        var count = CreateLabel(string.Empty, 12.5, Color.FromArgb("#565959"), FontAttributes.Bold);
        var list = new VerticalStackLayout { Spacing = 9 };
        search.TextChanged += (_, args) => { _directoryQuery = args.NewTextValue ?? string.Empty; RenderDirectoryList(list, count); };
        var toolbar = new Grid
        {
            ColumnDefinitions = new ColumnDefinitionCollection { new(GridLength.Star), new(GridLength.Auto) },
            ColumnSpacing = 8
        };
        toolbar.Children.Add(search);
        var add = CreateButton($"+ Add {(_directoryType == "student" ? "Student" : "Professor")}", primary: true);
        add.IsVisible = _directoryStatus == "active";
        add.Clicked += (_, _) => { _editingDirectoryType = _directoryType; _editingDirectoryId = string.Empty; RenderActiveTab(); };
        Grid.SetColumn((BindableObject)add, 1); toolbar.Children.Add(add);
        content.Children.Add(toolbar);
        content.Children.Add(count);
        if (!string.IsNullOrEmpty(_editingDirectoryType))
            content.Children.Add(BuildDirectoryEditor());
        content.Children.Add(list);
        RenderDirectoryList(list, count);
        return content;
    }

    private View BuildDirectoryEditor()
    {
        bool student = _editingDirectoryType == "student";
        bool editing = !string.IsNullOrEmpty(_editingDirectoryId);
        StaffStudentRecord? studentRecord = student ? StaffPortalStore.Students.FirstOrDefault(item => item.StudentId == _editingDirectoryId) : null;
        StaffProfessorRecord? professorRecord = !student ? StaffPortalStore.Professors.FirstOrDefault(item => item.ProfessorId == _editingDirectoryId) : null;
        var body = new VerticalStackLayout { Spacing = 8 };
        body.Children.Add(CreateLabel(editing ? $"Edit {(student ? "Student" : "Professor")} Roster Record" : $"Add {(student ? "Student" : "Professor")} to Campus Directory", 15, Color.FromArgb("#232F3E"), FontAttributes.Bold));
        body.Children.Add(CreateLabel(student ? "Student health and guardian details are maintained separately by the School Nurse." : "Medical information and emergency contacts are Nurse-only.", 11.5, Color.FromArgb("#565959")));
        var id = CreateEntry(student ? studentRecord?.StudentId : professorRecord?.ProfessorId, student ? "e.g. 2026-02410" : "e.g. FAC-0012");
        id.IsReadOnly = editing;
        var name = CreateEntry(student ? studentRecord?.Name : professorRecord?.Name, "Full name");
        body.Children.Add(CreateField(student ? "Student ID" : "Faculty ID", id));
        body.Children.Add(CreateField(student ? "Student full name" : "Professor full name", name));
        Entry? title = null, department = null, courses = null, email = null, phone = null, office = null;
        Picker? program = null;
        if (student)
        {
            List<string> options = StaffPortalStore.StudentCourses.Concat(StaffPortalStore.StudentStrands).ToList();
            program = new Picker { Title = "Choose course or strand", ItemsSource = options, SelectedItem = options.Contains(studentRecord?.Program ?? string.Empty) ? studentRecord!.Program : options.FirstOrDefault(), HeightRequest = 48, BackgroundColor = Colors.White, TextColor = Color.FromArgb("#232F3E") };
            body.Children.Add(CreateField("Enrolled course or strand", program));
        }
        else
        {
            title = CreateEntry(professorRecord?.Title ?? "Professor", "Professor / instructor");
            department = CreateEntry(professorRecord?.Department, "Department or program");
            courses = CreateEntry(professorRecord?.CoursesTaught, "Separate courses with commas");
            email = CreateEntry(professorRecord?.WorkEmail, "name@school.edu");
            phone = CreateEntry(professorRecord?.WorkPhone, "Campus contact number");
            office = CreateEntry(professorRecord?.Office, "Building, room, or office");
            body.Children.Add(CreateField("Title / position", title));
            body.Children.Add(CreateField("Department", department));
            body.Children.Add(CreateField("Courses taught", courses));
            body.Children.Add(CreateField("Work email", email));
            body.Children.Add(CreateField("Work phone", phone));
            body.Children.Add(CreateField("Office / campus location", office));
        }
        var actions = CreateWrappingButtonRow();
        var cancel = CreateButton("Cancel", primary: false);
        cancel.Clicked += (_, _) => { _editingDirectoryType = string.Empty; _editingDirectoryId = string.Empty; RenderActiveTab(); };
        var save = CreateButton(editing ? "Save Record" : student ? "Add Student" : "Add Professor", primary: true);
        save.Clicked += (_, _) => SaveDirectoryRecord(student, editing, id, name, program, title, department, courses, email, phone, office);
        AddWrappingButton(actions, cancel); AddWrappingButton(actions, save);
        body.Children.Add(actions);
        return CreatePaneCard(body);
    }

    private void SaveDirectoryRecord(bool student, bool editing, Entry id, Entry name, Picker? program, Entry? title, Entry? department, Entry? courses, Entry? email, Entry? phone, Entry? office)
    {
        string recordId = (id.Text ?? string.Empty).Trim();
        string fullName = (name.Text ?? string.Empty).Trim();
        if (string.IsNullOrWhiteSpace(recordId) || string.IsNullOrWhiteSpace(fullName))
        {
            ShowToast("Enter an ID and full name.");
            return;
        }
        if (student)
        {
            string selectedProgram = program?.SelectedItem as string ?? string.Empty;
            if (string.IsNullOrWhiteSpace(selectedProgram)) { ShowToast("Choose a course or strand."); return; }
            StaffStudentRecord? existing = StaffPortalStore.Students.FirstOrDefault(item => item.StudentId.Equals(recordId, StringComparison.OrdinalIgnoreCase));
            if (!editing && existing is not null) { ShowToast($"Student ID {recordId} already exists."); return; }
            if (editing && existing is not null)
            {
                existing.Name = fullName;
                existing.Program = selectedProgram;
                existing.ProgramType = StaffPortalStore.StudentCourses.Contains(selectedProgram) ? "course" : "strand";
            }
            else
            {
                StaffPortalStore.Students.Add(new StaffStudentRecord
                {
                    StudentId = recordId,
                    Name = fullName,
                    Program = selectedProgram,
                    ProgramType = StaffPortalStore.StudentCourses.Contains(selectedProgram) ? "course" : "strand",
                    BloodType = "Not documented",
                    KnownAllergies = "Not documented",
                    MedicalConditions = "No condition documented",
                    GuardianName = "Not documented",
                    GuardianPhone = "Not documented",
                    Active = true
                });
            }
        }
        else
        {
            string dept = (department?.Text ?? string.Empty).Trim();
            if (string.IsNullOrWhiteSpace(dept)) { ShowToast("Enter a department."); return; }
            StaffProfessorRecord? existing = StaffPortalStore.Professors.FirstOrDefault(item => item.ProfessorId.Equals(recordId, StringComparison.OrdinalIgnoreCase));
            if (!editing && existing is not null) { ShowToast($"Faculty ID {recordId} already exists."); return; }
            if (editing && existing is not null)
            {
                existing.Name = fullName;
                existing.Title = string.IsNullOrWhiteSpace(title?.Text) ? "Professor" : title!.Text.Trim();
                existing.Department = dept;
                existing.CoursesTaught = courses?.Text?.Trim() ?? string.Empty;
                existing.WorkEmail = email?.Text?.Trim() ?? string.Empty;
                existing.WorkPhone = phone?.Text?.Trim() ?? string.Empty;
                existing.Office = office?.Text?.Trim() ?? string.Empty;
            }
            else
            {
                StaffPortalStore.Professors.Add(new StaffProfessorRecord
                {
                    ProfessorId = recordId,
                    Name = fullName,
                    Title = string.IsNullOrWhiteSpace(title?.Text) ? "Professor" : title!.Text.Trim(),
                    Department = dept,
                    CoursesTaught = courses?.Text?.Trim() ?? string.Empty,
                    WorkEmail = email?.Text?.Trim() ?? string.Empty,
                    WorkPhone = phone?.Text?.Trim() ?? string.Empty,
                    Office = office?.Text?.Trim() ?? string.Empty,
                    Active = true
                });
            }
        }
        _editingDirectoryType = string.Empty;
        _editingDirectoryId = string.Empty;
        RenderActiveTab();
        ShowToast($"{(editing ? "Updated" : "Added")} {(student ? "student" : "professor")} {fullName}.");
    }

    private void RenderDirectoryList(VerticalStackLayout list, Label count)
    {
        list.Children.Clear();
        bool student = _directoryType == "student";
        bool archived = _directoryStatus == "archived";
        string query = _directoryQuery.Trim();
        int shown;
        if (student)
        {
            List<StaffStudentRecord> records = StaffPortalStore.Students.Where(item => item.Active != archived)
                .Where(item => string.IsNullOrWhiteSpace(query) || item.Name.Contains(query, StringComparison.OrdinalIgnoreCase) || item.StudentId.Contains(query, StringComparison.OrdinalIgnoreCase) || item.Program.Contains(query, StringComparison.OrdinalIgnoreCase))
                .OrderBy(item => item.Name).ToList();
            shown = records.Count;
            foreach (StaffStudentRecord record in records)
                list.Children.Add(BuildDirectoryRecordCard(record.Name, record.StudentId, record.Program, archived, () => StartEditDirectory("student", record.StudentId), () => ToggleStudentArchive(record)));
        }
        else
        {
            List<StaffProfessorRecord> records = StaffPortalStore.Professors.Where(item => item.Active != archived)
                .Where(item => string.IsNullOrWhiteSpace(query) || item.Name.Contains(query, StringComparison.OrdinalIgnoreCase) || item.ProfessorId.Contains(query, StringComparison.OrdinalIgnoreCase) || item.Department.Contains(query, StringComparison.OrdinalIgnoreCase) || item.CoursesTaught.Contains(query, StringComparison.OrdinalIgnoreCase))
                .OrderBy(item => item.Name).ToList();
            shown = records.Count;
            foreach (StaffProfessorRecord record in records)
                list.Children.Add(BuildDirectoryRecordCard(record.Name, record.ProfessorId, $"{record.Title} • {record.Department} • Courses: {EmptyAsNotListed(record.CoursesTaught)}", archived, () => StartEditDirectory("professor", record.ProfessorId), () => ToggleProfessorArchive(record)));
        }
        count.Text = $"{shown} {(archived ? "archived" : "current")} {(student ? "student" : "professor")} record{(shown == 1 ? string.Empty : "s")}";
        if (shown == 0)
            list.Children.Add(CreateNoticeCard($"No {(archived ? "archived" : "current")} {(student ? "student" : "professor")} records match this filter."));
    }

    private View BuildDirectoryRecordCard(string name, string id, string details, bool archived, Action edit, Action toggle)
    {
        var body = new VerticalStackLayout { Spacing = 5 };
        body.Children.Add(CreateLabel(name, 15, Color.FromArgb("#232F3E"), FontAttributes.Bold));
        body.Children.Add(CreateLabel($"{id} • {(archived ? "Archived" : "Current")}", 12, Color.FromArgb("#37475A"), FontAttributes.Bold));
        body.Children.Add(CreateLabel(details, 12, Color.FromArgb("#565959")));
        var actions = CreateWrappingButtonRow();
        var editButton = CreateButton("Edit", primary: false);
        editButton.Clicked += (_, _) => edit();
        var archiveButton = CreateButton(archived ? "Restore" : "Archive", primary: false);
        archiveButton.Clicked += (_, _) => toggle();
        AddWrappingButton(actions, editButton); AddWrappingButton(actions, archiveButton);
        body.Children.Add(actions);
        return CreatePaneCard(body);
    }

    private void StartEditDirectory(string type, string id)
    {
        _directoryType = type;
        _directoryStatus = (type == "student"
            ? StaffPortalStore.Students.FirstOrDefault(item => item.StudentId == id)?.Active
            : StaffPortalStore.Professors.FirstOrDefault(item => item.ProfessorId == id)?.Active) == false ? "archived" : "active";
        _editingDirectoryType = type;
        _editingDirectoryId = id;
        RenderActiveTab();
    }

    private void ToggleStudentArchive(StaffStudentRecord record)
    {
        record.Active = !record.Active;
        _directoryStatus = record.Active ? "active" : "archived";
        RenderActiveTab();
        ShowToast($"Student {record.Name} {(record.Active ? "restored to current roster" : "archived")}.");
    }

    private void ToggleProfessorArchive(StaffProfessorRecord record)
    {
        record.Active = !record.Active;
        _directoryStatus = record.Active ? "active" : "archived";
        RenderActiveTab();
        ShowToast($"Professor {record.Name} {(record.Active ? "restored to current roster" : "archived")}.");
    }

    // ------------------------------------------------------------
    // Administrator-only staff account list and editing controls
    // ------------------------------------------------------------
    private View BuildStaffAccountsPane()
    {
        var content = CreatePaneStack();
        content.Children.Add(CreateSectionHeading("Staff Accounts", "Hard-coded demo identities only. This does not create production authentication or authorization."));
        StaffDemoAccount? editing = string.IsNullOrEmpty(_editingStaffId) ? null : StaffDemoAccount.Find(_editingStaffId);
        var name = CreateEntry(editing?.Name, "e.g. Nurse Carlo Mendoza, RN");
        var id = CreateEntry(editing?.Id, "e.g. NURSE-02");
        id.IsReadOnly = editing is not null;
        var role = new Picker
        {
            Title = "Prototype role",
            ItemsSource = new[] { "School Nurse", "Campus Security", "Administrator" },
            SelectedItem = editing?.Role ?? "School Nurse",
            HeightRequest = 48,
            BackgroundColor = Colors.White,
            TextColor = Color.FromArgb("#232F3E")
        };
        var department = CreateEntry(editing?.Department ?? "Campus Health Clinic", "Department");
        var password = CreateEntry(editing?.Password, editing is null ? "staff123" : "New password");
        password.IsPassword = true;
        var form = new VerticalStackLayout { Spacing = 8 };
        form.Children.Add(CreateLabel(editing is null ? "Create Local Prototype Account" : $"Update Local Prototype Account ({editing.Id})", 15, Color.FromArgb("#232F3E"), FontAttributes.Bold));
        form.Children.Add(CreateField("Full Name & Title", name));
        form.Children.Add(CreateField("Assigned Staff ID", id));
        form.Children.Add(CreateField("Prototype role (shown behavior only)", role));
        form.Children.Add(CreateField("Department", department));
        form.Children.Add(CreateField("Password", password));
        var actions = CreateWrappingButtonRow();
        var save = CreateButton(editing is null ? "+ Create Local Prototype Account" : "Save Local Account Updates", primary: true);
        save.Clicked += (_, _) =>
        {
            if (string.IsNullOrWhiteSpace(name.Text) || string.IsNullOrWhiteSpace(id.Text) || string.IsNullOrWhiteSpace(password.Text) || string.IsNullOrWhiteSpace(department.Text) || role.SelectedItem is not string selectedRole)
            {
                ShowToast("Complete all staff-account fields.");
                return;
            }
            if (editing is null)
            {
                if (!StaffDemoAccount.TryAdd(id.Text, password.Text.Trim(), name.Text, selectedRole, department.Text, out _))
                {
                    ShowToast($"Staff ID {id.Text.Trim().ToUpperInvariant()} already exists or required fields are missing.");
                    return;
                }
                ShowToast($"Created local prototype account {id.Text.Trim().ToUpperInvariant()} ({selectedRole}).");
            }
            else
            {
                editing.Name = name.Text.Trim();
                editing.Role = selectedRole;
                editing.Department = department.Text.Trim();
                editing.Password = password.Text.Trim();
                editing.Permissions = StaffDemoAccount.GetDefaultPermissions(selectedRole);
                if (editing.Id == _staffAccount.Id) UpdateSessionHeader();
                ShowToast($"Updated local prototype account {editing.Id}.");
            }
            _editingStaffId = string.Empty;
            RefreshPortal();
        };
        AddWrappingButton(actions, save);
        if (editing is not null)
        {
            var cancel = CreateButton("Cancel", primary: false);
            cancel.Clicked += (_, _) => { _editingStaffId = string.Empty; RenderActiveTab(); };
            AddWrappingButton(actions, cancel);
        }
        form.Children.Add(actions);
        content.Children.Add(CreateNoticeCard("Browser/app-only prototype: staff IDs, passwords, and role screens remain in memory. Production identity and authorization require a trusted server."));
        content.Children.Add(CreatePaneCard(form));

        foreach (StaffDemoAccount account in StaffDemoAccount.DemoAccounts)
        {
            var body = new VerticalStackLayout { Spacing = 5 };
            body.Children.Add(CreateLabel(account.Name, 15, Color.FromArgb("#232F3E"), FontAttributes.Bold));
            body.Children.Add(CreateLabel($"{account.Id} • {account.Role} • {(account.IsActive ? "Active" : "Disabled")}", 12, Color.FromArgb("#37475A"), FontAttributes.Bold));
            body.Children.Add(CreateLabel($"Department: {account.Department}", 12, Color.FromArgb("#565959")));
            body.Children.Add(CreateLabel($"Prototype role view: {account.Permissions}", 11.5, Color.FromArgb("#565959")));
            var actionsRow = CreateWrappingButtonRow();
            var editButton = CreateButton("Edit", primary: false);
            editButton.Clicked += (_, _) => { _editingStaffId = account.Id; RenderActiveTab(); };
            AddWrappingButton(actionsRow, editButton);
            if (account.Id != _staffAccount.Id)
            {
                var toggle = CreateButton(account.IsActive ? "Disable" : "Enable", primary: false);
                toggle.Clicked += (_, _) =>
                {
                    account.IsActive = !account.IsActive;
                    RenderActiveTab();
                    ShowToast($"{account.Id} {(account.IsActive ? "enabled" : "disabled")}.");
                };
                AddWrappingButton(actionsRow, toggle);
            }
            body.Children.Add(actionsRow);
            content.Children.Add(CreatePaneCard(body));
        }
        return content;
    }

    // ------------------------------------------------------------
    // Shared native UI helpers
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
            string value = percentageMetricIndex == index ? $"{metrics[index].Value}%" : metrics[index].Value.ToString(CultureInfo.InvariantCulture);
            double size = metrics[index].Label == "Most Common Category" || metrics[index].Label == "Highest Incident Location" ? 17 : 25;
            if (highlightFirst && index == 0)
                size = 28;
            Border card = CreateAdminMetricCard(value, metrics[index].Label, index, size);
            Grid.SetRow(card, index / 2);
            Grid.SetColumn(card, index % 2);
            grid.Children.Add(card);
        }
        return grid;
    }

    private VerticalStackLayout CreatePaneStack() => new() { Spacing = 10 };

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
        var stack = new VerticalStackLayout { Spacing = 3, Margin = new Thickness(0, 0, 0, 2) };
        stack.Children.Add(CreateLabel(title, 17.5, Color.FromArgb("#232F3E"), FontAttributes.Bold));
        if (!string.IsNullOrWhiteSpace(description))
            stack.Children.Add(CreateLabel(description, 11, Color.FromArgb("#565959")));

        var heading = new Grid
        {
            ColumnDefinitions = new ColumnDefinitionCollection { new(new GridLength(3)), new(GridLength.Star) },
            ColumnSpacing = 9,
            Margin = new Thickness(0, 0, 0, 2)
        };
        heading.Children.Add(new BoxView
        {
            BackgroundColor = Color.FromArgb("#FF9900"),
            VerticalOptions = LayoutOptions.Fill,
            InputTransparent = true
        });
        Grid.SetColumn(stack, 1);
        heading.Children.Add(stack);
        return heading;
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
            Padding = new Thickness(13),
            BackgroundColor = Colors.White,
            Stroke = new SolidColorBrush(Color.FromArgb("#DDE2E6")),
            StrokeThickness = 1,
            StrokeShape = new RoundRectangle { CornerRadius = 13 },
            Shadow = new Shadow
            {
                Brush = Color.FromArgb("#232F3E"),
                Offset = new Point(0, 2),
                Radius = 8,
                Opacity = 0.055f
            },
            Content = content
        };
    }

    private View CreateNoticeCard(string text, bool success = false)
    {
        return new Border
        {
            Padding = new Thickness(10, 8),
            BackgroundColor = success ? Color.FromArgb("#EEF6F1") : Colors.White,
            Stroke = new SolidColorBrush(success ? Color.FromArgb("#B9D6C5") : Color.FromArgb("#DDE2E6")),
            StrokeThickness = 1,
            StrokeShape = new RoundRectangle { CornerRadius = 10 },
            Content = CreateLabel(text, 11, success ? Color.FromArgb("#234735") : Color.FromArgb("#37475A"), success ? FontAttributes.Bold : FontAttributes.None)
        };
    }

    private static Button CreateButton(string text, bool primary)
    {
        return new Button
        {
            Text = text,
            HeightRequest = primary ? 44 : 40,
            MinimumHeightRequest = primary ? 44 : 40,
            Padding = new Thickness(11, 5),
            CornerRadius = 9,
            BorderWidth = 1,
            BackgroundColor = Color.FromArgb(primary ? "#FF9900" : "#FFFFFF"),
            BorderColor = Color.FromArgb(primary ? "#FF9900" : "#DDE2E6"),
            TextColor = Color.FromArgb("#232F3E"),
            FontSize = 11.5,
            FontAttributes = FontAttributes.Bold
        };
    }

    private static Entry CreateEntry(string? initialValue, string placeholder)
    {
        return new Entry
        {
            Text = initialValue,
            Placeholder = placeholder,
            HeightRequest = 42,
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
        stack.Children.Add(CreateLabel(label, 11, Color.FromArgb("#37475A"), FontAttributes.Bold));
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
            HeightRequest = 42,
            BackgroundColor = Color.FromArgb("#F7F9FA"),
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
        AdminDrawerOverlay.IsVisible = false;
        IncidentOverlay.IsVisible = false;
        PhotoOverlay.IsVisible = false;
        StaffDemoAccount.Current = null;
        if (Shell.Current is not null && Shell.Current.Navigation.ModalStack.Count > 0)
            await Shell.Current.Navigation.PopModalAsync();
        else if (Navigation.ModalStack.Count > 0)
            await Navigation.PopModalAsync();
    }
}