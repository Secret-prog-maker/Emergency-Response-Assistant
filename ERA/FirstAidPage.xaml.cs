namespace ERA;

public partial class FirstAidPage : ContentPage
{
	public FirstAidPage()
	{
		InitializeComponent();
        ProfileButton.Text = FirebaseService.Instance?.Initials ?? "S";
    }

    private void ShowGuide(
            string title,
            string illustrationFile,
            string whatToDo,
            string whatToAvoid)
    {
        GuideTitleLabel.Text = title;
        GuideIllustration.Source = ImageSource.FromFile(illustrationFile);
        WhatToDoLabel.Text = whatToDo;
        WhatToAvoidLabel.Text = whatToAvoid;
        GuideOverlay.IsVisible = true;
    }

    private void OnMinorCutsClicked(object sender, EventArgs e)
    {
        ShowGuide(
            "Minor cuts",
            "first-aid-minor-cuts.svg",
            "Wash your hands if possible. If the wound is bleeding, apply steady pressure with clean gauze or cloth. Rinse a minor cut with running water and cover it with a clean dressing.",
            "Do not remove an object embedded in a wound. Seek prompt professional care for heavy bleeding, deep wounds, bites, or signs of infection.");
    }

    private void OnNosebleedsClicked(object sender, EventArgs e)
    {
        ShowGuide(
            "Nosebleeds",
            "first-aid-nosebleeds.svg",
            "Sit upright and lean slightly forward. Pinch the soft part of the nose continuously for 10 to 15 minutes while breathing through the mouth.",
            "Do not tilt the head back or pack the nose with tissue. Get urgent help for heavy bleeding, breathing trouble, injury, or bleeding that does not stop.");
    }

    private void OnBurnsClicked(object sender, EventArgs e)
    {
        ShowGuide(
            "Burns",
            "first-aid-burns.svg",
            "Move away from the heat source. Cool a minor burn under cool running water for 20 minutes if available, and remove nearby jewelry or tight items before swelling.",
            "Do not use ice, butter, or creams on a serious burn. Get urgent professional help for large, deep, chemical, electrical, face, hand, or joint burns.");
    }

    private void OnSprainsClicked(object sender, EventArgs e)
    {
        ShowGuide(
            "Sprains",
            "first-aid-sprains.svg",
            "Stop activity and protect the injured area. Rest it and use a wrapped cold pack for short periods. Ask a school adult or nurse for help.",
            "Do not force movement or apply ice directly to skin. Seek professional assessment for severe pain, deformity, numbness, or inability to bear weight.");
    }

    private void OnFaintingClicked(object sender, EventArgs e)
    {
        ShowGuide(
            "Fainting",
            "first-aid-fainting.svg",
            "Help the person lie flat in a safe place and loosen tight clothing. Check whether they respond and are breathing normally. Ask someone to contact the school nurse.",
            "Do not make them stand quickly or give food or drink until fully alert. If they do not quickly wake, are injured, or breathing is abnormal, get emergency help immediately.");
    }

    private void OnUnresponsiveClicked(object sender, EventArgs e)
    {
        ShowGuide(
            "Unresponsive person",
            "first-aid-unresponsive.svg",
            "Ask someone to call the local emergency number and alert school staff immediately. Check for normal breathing. If trained, follow your training and use an AED if available.",
            "Do not leave the person alone, give food or drink, or move them if a serious injury is possible unless there is immediate danger. Follow dispatcher instructions.");
    }

    private void OnCloseGuideClicked(object sender, EventArgs e)
    {
        GuideOverlay.IsVisible = false;
    }

    private async void OnProfileClicked(object sender, EventArgs e)
    {
        await ProfilePageNavigation.OpenAsync(this);
    }

    private async void OnHomeTabClicked(object sender, EventArgs e)
    {
        await Shell.Current.GoToAsync(nameof(HomePage));
    }

    private void OnFirstAidTabClicked(object sender, EventArgs e)
    {
        // First aid is already open; this is the selected tab.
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