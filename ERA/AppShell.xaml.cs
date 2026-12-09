namespace ERA
{
    public partial class AppShell : Shell
    {
        public AppShell()
        {
            InitializeComponent();

            Routing.RegisterRoute(nameof(HomePage), typeof(HomePage));
            Routing.RegisterRoute(nameof(FirstAidPage), typeof(FirstAidPage));
            Routing.RegisterRoute(nameof(MyReportsPage), typeof(MyReportsPage));
            Routing.RegisterRoute(nameof(ContactsPage), typeof(ContactsPage));
            Routing.RegisterRoute(nameof(ReportIncidentPage), typeof(ReportIncidentPage));
            Routing.RegisterRoute(nameof(HealthProfilePage), typeof(HealthProfilePage));
        }
    }
}
