namespace ERA;

public partial class HealthProfilePage : ContentPage
{
    public HealthProfilePage()
    {
        InitializeComponent();
        BloodTypePicker.ItemsSource = new List<string>
            { "Prefer not to say", "A+", "A-", "B+", "B-", "AB+", "AB-", "O+", "O-", "Not sure" };
        ProgramTypePicker.ItemsSource = new List<string> { "Course", "Strand" };
        ProgramTypePicker.SelectedIndexChanged += (_, _) =>
        {
            ProgramPicker.ItemsSource = (ProgramTypePicker.SelectedItem as string) == "Course"
                ? StaffPortalStore.StudentCourses.ToList()
                : StaffPortalStore.StudentStrands.ToList();
        };
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        var fb = FirebaseService.Instance;
        if (fb == null) return;
        FullNameEntry.Text = fb.Name;
        try
        {
            var p = await fb.GetHealthProfileAsync(fb.StudentId);
            if (p == null) return;
            FullNameEntry.Text = string.IsNullOrWhiteSpace(p.FullName) ? fb.Name : p.FullName;
            BloodTypePicker.SelectedItem = string.IsNullOrEmpty(p.BloodType) ? null : p.BloodType;
            ProgramTypePicker.SelectedItem = string.IsNullOrEmpty(p.ProgramType) ? null
            : (p.ProgramType == "course" ? "Course" : "Strand");
            ProgramPicker.SelectedItem = string.IsNullOrEmpty(p.Program) ? null : p.Program;
            AllergiesEditor.Text = p.Allergies;
            ConditionsEditor.Text = p.Conditions;
            MedicationsEntry.Text = p.Medications;
            GuardianNameEntry.Text = p.GuardianName;
            GuardianPhoneEntry.Text = p.GuardianPhone;
            ConsentCheck.IsChecked = true;
        }
        catch { }
    }

    private async void OnSaveClicked(object sender, EventArgs e)
    {
        if (!ConsentCheck.IsChecked)
        {
            await DisplayAlertAsync("Consent needed", "Please tick the box to share this with the school nurse.", "OK");
            if (ProgramPicker.SelectedItem is null)
            {
                await DisplayAlertAsync("Program needed", "Please choose your course or strand.", "OK");
                return;
            }
            return;
        }
        try
        {
            await FirebaseService.Instance!.SaveHealthProfileAsync(new StudentHealthProfile
            {
                FullName = FullNameEntry.Text?.Trim() ?? "",
                BloodType = BloodTypePicker.SelectedItem as string ?? "",
                ProgramType = (ProgramTypePicker.SelectedItem as string) == "Course" ? "course" : "strand",
                Program = ProgramPicker.SelectedItem as string ?? "",
                Allergies = AllergiesEditor.Text?.Trim() ?? "",
                Conditions = ConditionsEditor.Text?.Trim() ?? "",
                Medications = MedicationsEntry.Text?.Trim() ?? "",
                GuardianName = GuardianNameEntry.Text?.Trim() ?? "",
                GuardianPhone = GuardianPhoneEntry.Text?.Trim() ?? ""
            });
            await DisplayAlertAsync("Saved", "Your health profile has been saved.", "OK");
            await Shell.Current.GoToAsync("..");
        }
        catch (Exception ex)
        {
            await DisplayAlertAsync("Could not save", ex.Message, "OK");
        }
    }

    private async void OnBackClicked(object sender, EventArgs e) => await Shell.Current.GoToAsync("..");
}