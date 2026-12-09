namespace ERA;

public partial class ProfilePage : ContentPage
{
    public ProfilePage()
    {
        InitializeComponent();
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        await LoadStudentProfileAsync();
    }

    private async Task LoadStudentProfileAsync()
    {
        var fb = FirebaseService.Instance;

        string studentId = !string.IsNullOrWhiteSpace(fb?.StudentId)
            ? fb!.StudentId
            : PrototypeReportStore.ActiveStudentId?.Trim() ?? string.Empty;

        string studentName = !string.IsNullOrWhiteSpace(fb?.Name)
            ? fb!.Name
            : string.IsNullOrWhiteSpace(PrototypeReportStore.ActiveStudentName)
                ? "Student"
                : PrototypeReportStore.ActiveStudentName.Trim();

        GuardianNameLabel.Text = "Not provided yet";
        GuardianNoteLabel.Text = "Tap \"Edit health profile\" to add an emergency contact.";
        MedicalNotesLabel.Text = "Not provided yet";
        MedicalNoteLabel.Text = "Tap \"Edit health profile\" to add your blood type and allergies.";

        try
        {
            if (fb != null && !string.IsNullOrWhiteSpace(studentId))
            {
                var p = await fb.GetHealthProfileAsync(studentId);
                if (p != null)
                {
                    if (!string.IsNullOrWhiteSpace(p.FullName))
                        studentName = p.FullName.Trim();

                    if (!string.IsNullOrWhiteSpace(p.GuardianName))
                    {
                        GuardianNameLabel.Text = p.GuardianName;
                        GuardianNoteLabel.Text = string.IsNullOrWhiteSpace(p.GuardianPhone)
                            ? "No phone number provided"
                            : p.GuardianPhone;
                    }

                    string blood = string.IsNullOrWhiteSpace(p.BloodType) ? "Blood type not provided" : $"Blood type {p.BloodType}";
                    string allergy = string.IsNullOrWhiteSpace(p.Allergies) ? "Allergies not provided" : $"Allergies: {p.Allergies}";
                    MedicalNotesLabel.Text = $"{blood} • {allergy}";

                    var extras = new List<string>();
                    if (!string.IsNullOrWhiteSpace(p.Conditions)) extras.Add($"Conditions: {p.Conditions}");
                    if (!string.IsNullOrWhiteSpace(p.Medications)) extras.Add($"Medication: {p.Medications}");
                    MedicalNoteLabel.Text = extras.Count > 0
                        ? string.Join(" • ", extras)
                        : "Shared with the school nurse for emergencies";
                }
            }
        }
        catch { }

        ProfileInitialsLabel.Text = GetInitials(studentName);
        ProfileFullNameLabel.Text = studentName;
        ProfileStudentIdLabel.Text = string.IsNullOrWhiteSpace(studentId)
            ? "Student ID not available"
            : $"Student ID: {studentId}";
    }

    private static string GetInitials(string fullName)
    {
        string[] nameParts = fullName.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        if (nameParts.Length == 0) return "ST";
        if (nameParts.Length == 1) return nameParts[0][0].ToString().ToUpperInvariant();
        return string.Concat(nameParts[0][0], nameParts[^1][0]).ToUpperInvariant();
    }

    private async void OnEditHealthClicked(object sender, EventArgs e)
    {
        await Shell.Current.GoToAsync(nameof(HealthProfilePage));
    }

    private async void OnBackToDashboardClicked(object sender, EventArgs e)
    {
        await Shell.Current.GoToAsync(nameof(HomePage));
    }

    private async void OnLogoutClicked(object sender, EventArgs e)
    {
        PrototypeReportStore.SetCurrentStudent(string.Empty);
        await Shell.Current.GoToAsync("//login");
    }
}