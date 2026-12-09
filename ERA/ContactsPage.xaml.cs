using Microsoft.Maui.Controls.Shapes;

namespace ERA;

public partial class ContactsPage : ContentPage
{
	public ContactsPage()
	{
		InitializeComponent();
	}

    protected override void OnAppearing()
    {
        base.OnAppearing();
        ProfileAvatarButton.Text = GetInitials(PrototypeReportStore.ActiveStudentName);
        RenderContacts();
    }

    private void RenderContacts()
    {
        // Resolve the named XAML container at runtime instead of relying on a generated field.
        // This keeps the page resilient if XAML source generation has not refreshed yet.
        VerticalStackLayout? contactsListHost = FindByName("ContactsListHost") as VerticalStackLayout;
        if (contactsListHost is null)
        {
            return;
        }

        contactsListHost.Children.Clear();
        foreach (SchoolContactRecord contact in SchoolContactsStore.Contacts.ToList())
        {
            var details = new VerticalStackLayout { Spacing = 3, VerticalOptions = LayoutOptions.Center };
            details.Children.Add(CreateLabel(contact.Name, 15, Color.FromArgb("#232F3E"), FontAttributes.Bold));
            details.Children.Add(CreateLabel(contact.Subtitle, 12.5, Color.FromArgb("#565959")));
            details.Children.Add(CreateLabel(contact.Phone, 12.5, Color.FromArgb("#232F3E"), FontAttributes.Bold));
            details.Children.Add(CreateLabel($"Availability: {contact.Availability}", 11.5, Color.FromArgb("#565959")));

            var call = new Button
            {
                Text = "CALL",
                WidthRequest = 76,
                MinimumWidthRequest = 76,
                HeightRequest = 44,
                MinimumHeightRequest = 44,
                Padding = new Thickness(8, 4),
                CornerRadius = 8,
                BackgroundColor = Color.FromArgb("#FF9900"),
                BorderWidth = 0,
                TextColor = Color.FromArgb("#232F3E"),
                FontSize = 13,
                FontAttributes = FontAttributes.Bold,
                VerticalOptions = LayoutOptions.Center,
                AutomationId = $"call-{contact.Id}",
                CommandParameter = contact.Name
            };
            AutomationProperties.SetName(call, $"Call {contact.Name}, prototype only");
            call.Clicked += OnCallContactClicked;

            var row = new Grid
            {
                ColumnDefinitions = new ColumnDefinitionCollection { new(GridLength.Star), new(GridLength.Auto) },
                ColumnSpacing = 12
            };
            row.Children.Add(details);
            Grid.SetColumn(call, 1);
            row.Children.Add(call);

            var card = new Border
            {
                Padding = new Thickness(15),
                BackgroundColor = Colors.White,
                Stroke = new SolidColorBrush(Color.FromArgb("#D5D9D9")),
                StrokeThickness = 1,
                StrokeShape = new RoundRectangle { CornerRadius = 12 },
                Shadow = new Shadow
                {
                    Brush = Color.FromArgb("#232F3E"),
                    Offset = new Point(0, 2),
                    Radius = 10,
                    Opacity = 0.08f
                },
                Content = row
            };
            contactsListHost.Children.Add(card);
        }
    }

    private async void OnProfileClicked(object sender, EventArgs e)
    {
        await ProfilePageNavigation.OpenAsync(this);
    }

    private async void OnCallContactClicked(object sender, EventArgs e)
    {
        string contactName = (sender as Button)?.CommandParameter?.ToString() ?? "This contact";
        await DisplayAlertAsync(
            "Prototype only",
            $"The call button for {contactName} does not place a real call. Confirm the school's official contact details before use.",
            "OK");
    }

    private async void OnHomeTabClicked(object sender, EventArgs e)
    {
        await Shell.Current.GoToAsync(nameof(HomePage));
    }

    private async void OnFirstAidTabClicked(object sender, EventArgs e)
    {
        await Shell.Current.GoToAsync(nameof(FirstAidPage));
    }

    private async void OnHistoryTabClicked(object sender, EventArgs e)
    {
        await Shell.Current.GoToAsync(nameof(MyReportsPage));
    }

    private void OnContactsTabClicked(object sender, EventArgs e)
    {
        // Contacts is already open; this is the selected tab.
    }

    private static Label CreateLabel(string text, double fontSize, Color color, FontAttributes fontAttributes = FontAttributes.None)
    {
        return new Label
        {
            Text = text,
            FontSize = fontSize,
            FontAttributes = fontAttributes,
            TextColor = color,
            LineBreakMode = LineBreakMode.WordWrap
        };
    }

    private static string GetInitials(string fullName)
    {
        string[] nameParts = (fullName ?? string.Empty).Split(' ', StringSplitOptions.RemoveEmptyEntries);
        if (nameParts.Length == 0)
        {
            return "ST";
        }

        if (nameParts.Length == 1)
        {
            return nameParts[0][0].ToString().ToUpperInvariant();
        }

        return string.Concat(nameParts[0][0], nameParts[^1][0]).ToUpperInvariant();
    }
}