namespace ERA;

public partial class ReportIncidentPage : ContentPage
{
    private string _selectedSeverity = "High Priority / Urgent";
    private string _selectedHelpType = "Medical emergency";
    private string _selectedBuilding = "Main / STI Academic Building";
    private string _selectedFloor = string.Empty;
    private string _selectedPhotoFileName = string.Empty;

    private byte[]? _selectedPhotoBytes;

    readonly FirebaseService _fb;

    public ReportIncidentPage(FirebaseService fb)
	{
		InitializeComponent();
        _fb = fb;

        SetSeverityCard(HighSeverityCard, LowSeverityCard, MediumSeverityCard, HighSeverityCard);
        SetChoiceButton(MedicalTypeButton, MedicalTypeButton, SecurityTypeButton, AccidentTypeButton, OtherTypeButton);
        SetChoiceButton(MainBuildingButton, MainBuildingButton, GymnasiumButton, ParkingAreaButton, OtherLocationButton);
    }

    private void OnLowPriorityClicked(object sender, EventArgs e)
    {
        _selectedSeverity = "Low Priority";
        SetSeverityCard(LowSeverityCard, LowSeverityCard, MediumSeverityCard, HighSeverityCard);
    }

    private void OnMediumPriorityClicked(object sender, EventArgs e)
    {
        _selectedSeverity = "Medium Priority";
        SetSeverityCard(MediumSeverityCard, LowSeverityCard, MediumSeverityCard, HighSeverityCard);
    }

    private void OnHighPriorityClicked(object sender, EventArgs e)
    {
        _selectedSeverity = "High Priority / Urgent";
        SetSeverityCard(HighSeverityCard, LowSeverityCard, MediumSeverityCard, HighSeverityCard);
    }

    private static void SetSeverityCard(Border selected, params Border[] group)
    {
        foreach (Border card in group)
        {
            bool isSelected = ReferenceEquals(card, selected);
            card.Background = new SolidColorBrush(Color.FromArgb(isSelected ? "#FF9900" : "#FFFFFF"));
            card.Stroke = new SolidColorBrush(Color.FromArgb(isSelected ? "#232F3E" : "#D5D9D9"));
        }
    }

    private void OnMedicalTypeClicked(object sender, EventArgs e)
    {
        _selectedHelpType = "Medical emergency";
        SetChoiceButton(MedicalTypeButton, MedicalTypeButton, SecurityTypeButton, AccidentTypeButton, OtherTypeButton);
    }

    private void OnSecurityTypeClicked(object sender, EventArgs e)
    {
        _selectedHelpType = "Security concern";
        SetChoiceButton(SecurityTypeButton, MedicalTypeButton, SecurityTypeButton, AccidentTypeButton, OtherTypeButton);
    }

    private void OnAccidentTypeClicked(object sender, EventArgs e)
    {
        _selectedHelpType = "Accident";
        SetChoiceButton(AccidentTypeButton, MedicalTypeButton, SecurityTypeButton, AccidentTypeButton, OtherTypeButton);
    }

    private void OnOtherTypeClicked(object sender, EventArgs e)
    {
        _selectedHelpType = "Other";
        SetChoiceButton(OtherTypeButton, MedicalTypeButton, SecurityTypeButton, AccidentTypeButton, OtherTypeButton);
    }

    private void OnMainBuildingClicked(object sender, EventArgs e)
    {
        SelectBuilding("Main / STI Academic Building", MainBuildingButton);
    }

    private void OnGymnasiumClicked(object sender, EventArgs e)
    {
        SelectBuilding("Gymnasium", GymnasiumButton);
    }

    private void OnParkingAreaClicked(object sender, EventArgs e)
    {
        SelectBuilding("Parking Area", ParkingAreaButton);
    }

    private void OnOtherLocationClicked(object sender, EventArgs e)
    {
        SelectBuilding("Other / Not sure", OtherLocationButton);
    }

    private void SelectBuilding(string building, Button selectedButton)
    {
        _selectedBuilding = building;
        SetChoiceButton(selectedButton, MainBuildingButton, GymnasiumButton, ParkingAreaButton, OtherLocationButton);

        bool isMainBuilding = building == "Main / STI Academic Building";
        FloorFieldGroup.IsVisible = isMainBuilding;
        if (!isMainBuilding)
        {
            _selectedFloor = string.Empty;
            ResetChoiceButtons(GroundFloorButton, MezzanineFloorButton, SecondFloorButton, ThirdFloorButton, FourthFloorButton, FifthFloorButton);
        }
    }

    private void OnGroundFloorClicked(object sender, EventArgs e)
    {
        SelectFloor("Ground Floor", GroundFloorButton);
    }

    private void OnMezzanineFloorClicked(object sender, EventArgs e)
    {
        SelectFloor("Mezzanine Floor", MezzanineFloorButton);
    }

    private void OnSecondFloorClicked(object sender, EventArgs e)
    {
        SelectFloor("2nd Floor", SecondFloorButton);
    }

    private void OnThirdFloorClicked(object sender, EventArgs e)
    {
        SelectFloor("3rd Floor", ThirdFloorButton);
    }

    private void OnFourthFloorClicked(object sender, EventArgs e)
    {
        SelectFloor("4th Floor", FourthFloorButton);
    }

    private void OnFifthFloorClicked(object sender, EventArgs e)
    {
        SelectFloor("5th Floor / Old Penthouse", FifthFloorButton);
    }

    private void SelectFloor(string floor, Button selectedButton)
    {
        _selectedFloor = floor;
        SetChoiceButton(selectedButton, GroundFloorButton, MezzanineFloorButton, SecondFloorButton, ThirdFloorButton, FourthFloorButton, FifthFloorButton);
    }

    private static void SetChoiceButton(Button selected, params Button[] group)
    {
        foreach (Button button in group)
        {
            bool isSelected = ReferenceEquals(button, selected);
            button.BackgroundColor = Color.FromArgb(isSelected ? "#FF9900" : "#FFFFFF");
            button.BorderColor = Color.FromArgb(isSelected ? "#232F3E" : "#D5D9D9");
            button.TextColor = Color.FromArgb("#232F3E");
        }
    }

    private static void ResetChoiceButtons(params Button[] group)
    {
        foreach (Button button in group)
        {
            button.BackgroundColor = Color.FromArgb("#FFFFFF");
            button.BorderColor = Color.FromArgb("#D5D9D9");
        }
    }

    private async void OnAttachPhotoClicked(object sender, EventArgs e)
    {
        try
        {
            var photo = await FilePicker.Default.PickAsync(new PickOptions
            {
                PickerTitle = "Select an optional photo",
                FileTypes = FilePickerFileType.Images
            });

            if (photo == null)
            {
                return;
            }

            _selectedPhotoFileName = photo.FileName;
            _selectedPhotoBytes = await PhotoHelper.PrepareAsync(photo);
            PhotoStatusLabel.Text = $"Attached: {_selectedPhotoFileName}";
            RemovePhotoButton.IsVisible = true;
        }
        catch (Exception)
        {
            await DisplayAlertAsync(
                "Photo not attached",
                "The photo could not be selected. You can still send the alert without a photo.",
                "OK");
        }
    }
    private async void OnTakePhotoClicked(object sender, EventArgs e)
    {
        try
        {
            if (!MediaPicker.Default.IsCaptureSupported)
            {
                await DisplayAlertAsync("Camera not available",
                    "This device can't take photos. Try attaching one instead.", "OK");
                return;
            }

            var status = await Permissions.CheckStatusAsync<Permissions.Camera>();
            if (status != PermissionStatus.Granted)
                status = await MainThread.InvokeOnMainThreadAsync(
                    () => Permissions.RequestAsync<Permissions.Camera>());

            if (status != PermissionStatus.Granted)
            {
                bool openSettings = await DisplayAlertAsync("Camera permission needed",
                    "ERA needs camera access to take a photo. Open settings to allow it?",
                    "Open settings", "Cancel");
                if (openSettings)
                    AppInfo.Current.ShowSettingsUI();
                return;
            }

            var photo = await MediaPicker.Default.CapturePhotoAsync();
            if (photo == null) return;

            _selectedPhotoFileName = photo.FileName;
            _selectedPhotoBytes = await PhotoHelper.PrepareAsync(photo);
            PhotoStatusLabel.Text = $"Attached: {_selectedPhotoFileName}";
            RemovePhotoButton.IsVisible = true;
        }
        catch (Exception ex)
        {
            await DisplayAlertAsync("Photo not attached", ex.Message, "OK");
        }
    }

    private void OnRemovePhotoClicked(object sender, EventArgs e)
    {
        _selectedPhotoFileName = string.Empty;
        PhotoStatusLabel.Text = "No photo attached. Do not delay getting help to take a photo.";
        RemovePhotoButton.IsVisible = false;
        _selectedPhotoBytes = null;
    }

    private async void OnSendAlertClicked(object sender, EventArgs e)
    {
        bool warnAfter = false;
        try
        {
            var check = await _fb.CheckCanReportAsync(_selectedHelpType);
            if (!check.Allowed)
            {
                await DisplayAlertAsync(check.Title, check.Message, "OK");
                return;
            }
            warnAfter = check.WarnAfter;
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine(ex.Message);
        }

        var roomParts = new List<string>();
        if (_selectedBuilding == "Main / STI Academic Building" && !string.IsNullOrWhiteSpace(_selectedFloor))
        {
            roomParts.Add(_selectedFloor);
        }

        if (!string.IsNullOrWhiteSpace(RoomEntry.Text))
        {
            roomParts.Add(RoomEntry.Text.Trim());
        }

        string room = string.Join(" • ", roomParts);
        IncidentReportRecord report = PrototypeReportStore.AddReport(
            _selectedHelpType,
            _selectedSeverity,
            _selectedBuilding,
            room,
            DetailsEditor.Text ?? string.Empty,
            _selectedPhotoFileName);

        string key;
        try
        {
            key = await _fb.SendReportAsync(new Report
            {
                StudentName = _fb.Name,
                StudentId = _fb.StudentId,
                Type = _selectedHelpType,
                Urgency = _selectedSeverity,
                Building = _selectedBuilding,
                Room = room,
                Details = DetailsEditor.Text ?? string.Empty,
                PhotoFileName = _selectedPhotoFileName ?? "",
                ReferenceId = report.Id.ToString()
            });
            report.FirebaseKey = key;
        }
        catch (Exception ex)
        {
            await DisplayAlertAsync("Could not reach the nurse", ex.Message, "OK");
            return;   // optional: stops the success screen from showing
        }

        if (_selectedPhotoBytes != null)
        {
            try
            {
                await _fb.UploadPhotoAsync(key, _selectedPhotoBytes);
            }
            catch (Exception ex)
            {
                await DisplayAlertAsync("Photo not uploaded",
                    "Your alert was sent, but the photo could not be uploaded.\n" + ex.Message, "OK");
            }
        }

        ReferenceNumberLabel.Text = $"Reference number: {report.Id}";
        SuccessOverlay.IsVisible = true;
        if (warnAfter)
            await DisplayAlertAsync("Warning",
                "You have sent 2 reports in the past hour. Further reports need a 5-minute wait, and more than 4 per hour will disable your account.",
                "OK");

    }

    private async void OnViewReportStatusClicked(object sender, EventArgs e)
    {
        SuccessOverlay.IsVisible = false;
        await Shell.Current.GoToAsync(nameof(MyReportsPage));
    }

    private async void OnBackToHomeFromSuccessClicked(object sender, EventArgs e)
    {
        SuccessOverlay.IsVisible = false;
        await Shell.Current.GoToAsync(nameof(HomePage));
    }

    private async void OnBackClicked(object sender, EventArgs e)
    {
        await Shell.Current.GoToAsync(nameof(HomePage));
    }

    private async void OnCancelClicked(object sender, EventArgs e)
    {
        await Shell.Current.GoToAsync(nameof(HomePage));
    }
}