using System;
using Microsoft.Maui.Controls;
using Microsoft.Maui.Controls.Shapes;
using Microsoft.Maui.Graphics;

namespace ERA;

/// <summary>
/// A single in-page medical-record dialog. The read-only More Info view and
/// the complete edit form share one overlay; no sequential native prompts.
/// </summary>
public sealed class MedicalRecordDialog : ContentView
{
    private static readonly Color Navy = Color.FromArgb("#232F3E");
    private static readonly Color Slate = Color.FromArgb("#37475A");
    private static readonly Color Muted = Color.FromArgb("#565959");
    private static readonly Color Orange = Color.FromArgb("#FF9900");
    private static readonly Color BorderColor = Color.FromArgb("#D5D9D9");
    private static readonly Color SoftBackground = Color.FromArgb("#F7F9FA");

    private readonly Label _titleLabel;
    private readonly Label _subtitleLabel;
    private readonly Grid _bodyHost;
    private readonly VerticalStackLayout _detailsStack;
    private readonly Grid _fieldsGrid;
    private readonly Button _editButton;
    private readonly Button _cancelButton;
    private readonly Button _saveButton;
    private readonly Grid _detailsView;
    private readonly Grid _editView;
    private readonly Grid _detailsFooter;
    private readonly Grid _editFooter;

    private readonly Label _bloodTypeCaption;
    private readonly Label _allergiesCaption;
    private readonly Label _conditionsCaption;
    private readonly Label _contactNameCaption;
    private readonly Label _contactPhoneCaption;
    private readonly Entry _bloodTypeEntry;
    private readonly Editor _allergiesEditor;
    private readonly Editor _conditionsEditor;
    private readonly Entry _contactNameEntry;
    private readonly Entry _contactPhoneEntry;
    private readonly View _bloodTypeField;
    private readonly View _allergiesField;
    private readonly View _conditionsField;
    private readonly View _contactNameField;
    private readonly View _contactPhoneField;

    private StaffStudentRecord? _student;
    private StaffProfessorRecord? _professor;
    private bool _editing;
    private int _configuredFieldColumns;

    public event EventHandler? RecordSaved;

    public MedicalRecordDialog()
    {
        IsVisible = false;
        ZIndex = 100;
        HorizontalOptions = LayoutOptions.Fill;
        VerticalOptions = LayoutOptions.Fill;

        var overlay = new Grid
        {
            Padding = new Thickness(12),
            BackgroundColor = Color.FromArgb("#99000000"),
            HorizontalOptions = LayoutOptions.Fill,
            VerticalOptions = LayoutOptions.Fill
        };
        Content = overlay;

        _titleLabel = new Label
        {
            Text = "Medical Record",
            FontSize = 23,
            FontAttributes = FontAttributes.Bold,
            TextColor = Navy,
            LineBreakMode = LineBreakMode.WordWrap
        };
        _subtitleLabel = new Label
        {
            FontSize = 15,
            TextColor = Muted,
            LineBreakMode = LineBreakMode.WordWrap
        };
        var closeButton = new Button
        {
            Text = "×",
            WidthRequest = 42,
            MinimumWidthRequest = 42,
            HeightRequest = 42,
            MinimumHeightRequest = 42,
            Padding = 0,
            FontSize = 29,
            BackgroundColor = Colors.Transparent,
            BorderColor = Colors.Transparent,
            TextColor = Slate
        };
        AutomationProperties.SetName(closeButton, "Close medical record");
        closeButton.Clicked += OnCloseClicked;

        var headerText = new VerticalStackLayout { Spacing = 2, VerticalOptions = LayoutOptions.Center };
        headerText.Children.Add(_titleLabel);
        headerText.Children.Add(_subtitleLabel);
        var header = new Grid
        {
            Padding = new Thickness(24, 14, 16, 8),
            ColumnDefinitions =
            {
                new ColumnDefinition(GridLength.Star),
                new ColumnDefinition(GridLength.Auto)
            },
            ColumnSpacing = 10,
            BackgroundColor = Colors.White
        };
        header.Add(headerText, 0, 0);
        header.Add(closeButton, 1, 0);

        _detailsStack = new VerticalStackLayout
        {
            Padding = new Thickness(28, 10, 28, 18),
            Spacing = 14
        };
        var detailsScroll = new ScrollView
        {
            Content = _detailsStack,
            VerticalScrollBarVisibility = ScrollBarVisibility.Always
        };
        _detailsView = new Grid();
        _detailsView.Children.Add(detailsScroll);

        var editInstructions = new Label
        {
            Text = "Update only information verified by the school clinic. Leave unavailable details as Not documented.",
            FontSize = 14,
            TextColor = Muted,
            LineBreakMode = LineBreakMode.WordWrap
        };
        _bloodTypeCaption = CreateFieldCaption("Blood type");
        _allergiesCaption = CreateFieldCaption("Known allergies");
        _conditionsCaption = CreateFieldCaption("Conditions / emergency history");
        _contactNameCaption = CreateFieldCaption("Guardian name / relationship");
        _contactPhoneCaption = CreateFieldCaption("Guardian contact number");

        _bloodTypeEntry = CreateEntry(Keyboard.Default, 52);
        _allergiesEditor = CreateEditor(112);
        _conditionsEditor = CreateEditor(112);
        _contactNameEntry = CreateEntry(Keyboard.Default, 56);
        _contactPhoneEntry = CreateEntry(Keyboard.Telephone, 56);

        _bloodTypeField = CreateInputField(_bloodTypeCaption, _bloodTypeEntry);
        _allergiesField = CreateInputField(_allergiesCaption, _allergiesEditor);
        _conditionsField = CreateInputField(_conditionsCaption, _conditionsEditor);
        _contactNameField = CreateInputField(_contactNameCaption, _contactNameEntry);
        _contactPhoneField = CreateInputField(_contactPhoneCaption, _contactPhoneEntry);

        _fieldsGrid = new Grid { ColumnSpacing = 14, RowSpacing = 14 };
        var editStack = new VerticalStackLayout
        {
            Padding = new Thickness(28, 8, 28, 18),
            Spacing = 14
        };
        editStack.Children.Add(editInstructions);
        editStack.Children.Add(_fieldsGrid);
        var editScroll = new ScrollView
        {
            Content = editStack,
            VerticalScrollBarVisibility = ScrollBarVisibility.Always
        };
        _editView = new Grid { IsVisible = false };
        _editView.Children.Add(editScroll);

        _bodyHost = new Grid();
        _bodyHost.Children.Add(_detailsView);
        _bodyHost.Children.Add(_editView);

        _editButton = CreateActionButton("Edit Student Medical Record", primary: true);
        _editButton.HorizontalOptions = LayoutOptions.End;
        _editButton.Clicked += (_, _) => BeginEditing();
        _detailsFooter = new Grid { Padding = new Thickness(20, 4, 24, 20) };
        _detailsFooter.Children.Add(_editButton);

        _cancelButton = CreateActionButton("Cancel", primary: false);
        _saveButton = CreateActionButton("Save", primary: true);
        _cancelButton.Clicked += (_, _) => ReturnToDetails();
        _saveButton.Clicked += (_, _) => SaveChanges();
        var editActions = new HorizontalStackLayout
        {
            Spacing = 10,
            HorizontalOptions = LayoutOptions.End,
            Padding = new Thickness(20, 4, 24, 20)
        };
        editActions.Children.Add(_cancelButton);
        editActions.Children.Add(_saveButton);
        _editFooter = new Grid { IsVisible = false };
        _editFooter.Children.Add(editActions);

        var cardLayout = new Grid
        {
            RowDefinitions =
            {
                new RowDefinition(new GridLength(4)),
                new RowDefinition(GridLength.Auto),
                new RowDefinition(GridLength.Star),
                new RowDefinition(GridLength.Auto)
            },
            BackgroundColor = Colors.White
        };
        var accentBar = new BoxView { BackgroundColor = Orange };
        Grid.SetRow(accentBar, 0);
        cardLayout.Children.Add(accentBar);
        Grid.SetRow(header, 1);
        cardLayout.Children.Add(header);
        Grid.SetRow(_bodyHost, 2);
        cardLayout.Children.Add(_bodyHost);
        Grid.SetRow(_detailsFooter, 3);
        cardLayout.Children.Add(_detailsFooter);
        Grid.SetRow(_editFooter, 3);
        cardLayout.Children.Add(_editFooter);

        var card = new Border
        {
            MaximumWidthRequest = 840,
            MaximumHeightRequest = 780,
            HorizontalOptions = LayoutOptions.Center,
            VerticalOptions = LayoutOptions.Center,
            BackgroundColor = Colors.White,
            Stroke = new SolidColorBrush(BorderColor),
            StrokeThickness = 1,
            Content = cardLayout,
            Shadow = new Shadow
            {
                Brush = new SolidColorBrush(Navy),
                Offset = new Point(0, 12),
                Radius = 28,
                Opacity = 0.24f
            }
        };
        card.StrokeShape = new RoundRectangle { CornerRadius = 18 };
        overlay.Children.Add(card);

        ConfigureFieldGrid(1);
    }

    protected override void OnSizeAllocated(double width, double height)
    {
        base.OnSizeAllocated(width, height);
        if (width > 0)
            ConfigureFieldGrid(width >= 720 ? 2 : 1);
    }

    public void ShowStudent(StaffStudentRecord student)
    {
        _student = student;
        _professor = null;
        _subtitleLabel.Text = $"{student.Name} • {student.StudentId}";
        _editButton.Text = "Edit Student Medical Record";
        _contactNameCaption.Text = "Guardian name / relationship";
        _contactPhoneCaption.Text = "Guardian contact number";
        PopulateDetails();
        ShowDetailsState();
        IsVisible = true;
    }

    public void ShowProfessor(StaffProfessorRecord professor)
    {
        _student = null;
        _professor = professor;
        _subtitleLabel.Text = $"{professor.Name} • {professor.ProfessorId}";
        _editButton.Text = "Edit Professor Medical Record";
        _contactNameCaption.Text = "Emergency contact name / relationship";
        _contactPhoneCaption.Text = "Emergency contact number";
        PopulateDetails();
        ShowDetailsState();
        IsVisible = true;
    }

    private void PopulateDetails()
    {
        _detailsStack.Children.Clear();
        _detailsStack.Children.Add(CreateSectionHeading("Medical / Emergency Information"));

        if (_student is not null)
        {
            _detailsStack.Children.Add(CreateInfoCard(
                ("Blood type", _student.BloodType),
                ("Known allergies", _student.KnownAllergies),
                ("Conditions / emergency history", _student.MedicalConditions)));
            _detailsStack.Children.Add(new Label
            {
                Text = "Health information should be verified and maintained by the School Nurse.",
                FontSize = 13.5,
                TextColor = Muted,
                LineBreakMode = LineBreakMode.WordWrap
            });
            _detailsStack.Children.Add(CreateSectionHeading("Emergency Contact"));
            _detailsStack.Children.Add(CreateInfoCard(
                ("Guardian name / relationship", _student.GuardianName),
                ("Guardian contact number", _student.GuardianPhone)));
        }
        else if (_professor is not null)
        {
            _detailsStack.Children.Add(CreateInfoCard(
                ("Faculty", $"{_professor.Title} • {_professor.Department}"),
                ("Faculty ID", _professor.ProfessorId),
                ("Blood type", _professor.BloodType),
                ("Known allergies", _professor.KnownAllergies),
                ("Conditions / emergency history", _professor.MedicalConditions)));
            _detailsStack.Children.Add(CreateSectionHeading("Emergency Contact"));
            _detailsStack.Children.Add(CreateInfoCard(
                ("Emergency contact name / relationship", _professor.EmergencyContactName),
                ("Emergency contact number", _professor.EmergencyContactPhone)));
        }
    }

    private void BeginEditing()
    {
        if (_student is not null)
        {
            _bloodTypeEntry.Text = _student.BloodType;
            _allergiesEditor.Text = _student.KnownAllergies;
            _conditionsEditor.Text = _student.MedicalConditions;
            _contactNameEntry.Text = _student.GuardianName;
            _contactPhoneEntry.Text = _student.GuardianPhone;
        }
        else if (_professor is not null)
        {
            _bloodTypeEntry.Text = _professor.BloodType;
            _allergiesEditor.Text = _professor.KnownAllergies;
            _conditionsEditor.Text = _professor.MedicalConditions;
            _contactNameEntry.Text = _professor.EmergencyContactName;
            _contactPhoneEntry.Text = _professor.EmergencyContactPhone;
        }

        _editing = true;
        _titleLabel.Text = "Medical Record";
        _detailsView.IsVisible = false;
        _editView.IsVisible = true;
        _detailsFooter.IsVisible = false;
        _editFooter.IsVisible = true;
    }

    private void SaveChanges()
    {
        if (_student is not null)
        {
            _student.BloodType = Normalize(_bloodTypeEntry.Text, "Not documented");
            _student.KnownAllergies = Normalize(_allergiesEditor.Text, "Not documented");
            _student.MedicalConditions = Normalize(_conditionsEditor.Text, "No condition documented");
            _student.GuardianName = Normalize(_contactNameEntry.Text, "Not documented");
            _student.GuardianPhone = Normalize(_contactPhoneEntry.Text, "Not documented");
        }
        else if (_professor is not null)
        {
            _professor.BloodType = Normalize(_bloodTypeEntry.Text, "Not documented");
            _professor.KnownAllergies = Normalize(_allergiesEditor.Text, "Not documented");
            _professor.MedicalConditions = Normalize(_conditionsEditor.Text, "No condition documented");
            _professor.EmergencyContactName = Normalize(_contactNameEntry.Text, "Not documented");
            _professor.EmergencyContactPhone = Normalize(_contactPhoneEntry.Text, "Not documented");
        }

        PopulateDetails();
        ShowDetailsState();
        RecordSaved?.Invoke(this, EventArgs.Empty);
    }

    private void ReturnToDetails()
    {
        PopulateDetails();
        ShowDetailsState();
    }

    private void ShowDetailsState()
    {
        _editing = false;
        _titleLabel.Text = "Medical Record";
        _detailsView.IsVisible = true;
        _editView.IsVisible = false;
        _detailsFooter.IsVisible = true;
        _editFooter.IsVisible = false;
    }

    private void OnCloseClicked(object? sender, EventArgs e)
    {
        if (_editing)
        {
            ReturnToDetails();
            return;
        }

        IsVisible = false;
    }

    private void ConfigureFieldGrid(int columns)
    {
        if (_configuredFieldColumns == columns)
            return;

        _configuredFieldColumns = columns;
        _fieldsGrid.Children.Clear();
        _fieldsGrid.RowDefinitions.Clear();
        _fieldsGrid.ColumnDefinitions.Clear();
        for (int column = 0; column < columns; column++)
            _fieldsGrid.ColumnDefinitions.Add(new ColumnDefinition(GridLength.Star));

        int rows = columns == 2 ? 3 : 5;
        for (int row = 0; row < rows; row++)
            _fieldsGrid.RowDefinitions.Add(new RowDefinition(GridLength.Auto));

        if (columns == 2)
        {
            AddField(_bloodTypeField, 0, 0);
            AddField(_allergiesField, 0, 1);
            AddField(_conditionsField, 1, 0, 2);
            AddField(_contactNameField, 2, 0);
            AddField(_contactPhoneField, 2, 1);
        }
        else
        {
            AddField(_bloodTypeField, 0, 0);
            AddField(_allergiesField, 1, 0);
            AddField(_conditionsField, 2, 0);
            AddField(_contactNameField, 3, 0);
            AddField(_contactPhoneField, 4, 0);
        }
    }

    private void AddField(View field, int row, int column, int columnSpan = 1)
    {
        Grid.SetRow(field, row);
        Grid.SetColumn(field, column);
        Grid.SetColumnSpan(field, columnSpan);
        _fieldsGrid.Children.Add(field);
    }

    private static Border CreateInfoCard(params (string Caption, string Value)[] fields)
    {
        var values = new VerticalStackLayout { Spacing = 12 };
        foreach ((string caption, string value) in fields)
        {
            var pair = new VerticalStackLayout { Spacing = 3 };
            pair.Children.Add(new Label
            {
                Text = caption.ToUpperInvariant(),
                FontSize = 11.5,
                FontAttributes = FontAttributes.Bold,
                TextColor = Muted
            });
            pair.Children.Add(new Label
            {
                Text = string.IsNullOrWhiteSpace(value) ? "Not documented" : value,
                FontSize = 15.5,
                FontAttributes = FontAttributes.Bold,
                TextColor = Navy,
                LineBreakMode = LineBreakMode.WordWrap
            });
            values.Children.Add(pair);
        }

        return CreateCard(values);
    }

    private static Label CreateSectionHeading(string text)
    {
        return new Label
        {
            Text = text,
            FontSize = 18,
            FontAttributes = FontAttributes.Bold,
            TextColor = Navy,
            Margin = new Thickness(0, 2, 0, 0)
        };
    }

    private static Border CreateCard(View content)
    {
        var border = new Border
        {
            Padding = new Thickness(15),
            BackgroundColor = SoftBackground,
            Stroke = new SolidColorBrush(BorderColor),
            StrokeThickness = 1,
            Content = content
        };
        border.StrokeShape = new RoundRectangle { CornerRadius = 13 };
        return border;
    }

    private static Label CreateFieldCaption(string text)
    {
        return new Label
        {
            Text = text,
            FontSize = 17,
            FontAttributes = FontAttributes.Bold,
            TextColor = Navy,
            LineBreakMode = LineBreakMode.WordWrap
        };
    }

    private static Entry CreateEntry(Keyboard keyboard, double height)
    {
        return new Entry
        {
            HeightRequest = height,
            FontSize = 18,
            TextColor = Navy,
            PlaceholderColor = Muted,
            BackgroundColor = Colors.White,
            Keyboard = keyboard,
            VerticalOptions = LayoutOptions.Center
        };
    }

    private static Editor CreateEditor(double height)
    {
        return new Editor
        {
            HeightRequest = height,
            FontSize = 17,
            TextColor = Navy,
            PlaceholderColor = Muted,
            BackgroundColor = Colors.White,
            VerticalOptions = LayoutOptions.Start
        };
    }

    private static View CreateInputField(Label caption, View input)
    {
        var controlBorder = new Border
        {
            Padding = new Thickness(11, 7),
            BackgroundColor = Colors.White,
            Stroke = new SolidColorBrush(BorderColor),
            StrokeThickness = 1,
            Content = input
        };
        controlBorder.StrokeShape = new RoundRectangle { CornerRadius = 12 };
        var field = new VerticalStackLayout { Spacing = 7 };
        field.Children.Add(caption);
        field.Children.Add(controlBorder);
        return field;
    }

    private static Button CreateActionButton(string text, bool primary)
    {
        var button = new Button
        {
            Text = text,
            HeightRequest = 50,
            MinimumHeightRequest = 50,
            Padding = new Thickness(18, 6),
            CornerRadius = 10,
            FontSize = 14,
            FontAttributes = FontAttributes.Bold,
            BackgroundColor = primary ? Orange : Colors.White,
            BorderColor = primary ? Orange : Slate,
            BorderWidth = 1,
            TextColor = primary ? Navy : Slate
        };
        return button;
    }

    private static string Normalize(string? value, string fallback)
    {
        return string.IsNullOrWhiteSpace(value) ? fallback : value.Trim();
    }
}
