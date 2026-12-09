using ERA;
using Firebase.Auth;
using Firebase.Auth.Providers;
using Firebase.Database;
using Firebase.Database.Query;
using Plugin.LocalNotification;
using Plugin.LocalNotification.AndroidOption;
using Plugin.LocalNotification.Core.Models;
using Plugin.LocalNotification.Core.Models.AndroidOption;
using System.Globalization;

public class ReportStatusUpdate
{
    public string Status { get; set; } = "";
    public int Stage { get; set; }
    public string AcknowledgedBy { get; set; } = "";
    public string AssignedResponder { get; set; } = "";
    public long UpdatedAt { get; set; }
}

public class FirebaseService
{
    public static FirebaseService? Instance { get; private set; }

    public FirebaseService()
    {
        Instance = this;
    }

    const string ApiKey = "AIzaSyCC8PveZ9gpmmtBL-b414IgZBJqC4BK1fU";
    const string DbUrl = "https://era-database-d661b-default-rtdb.asia-southeast1.firebasedatabase.app/";

    readonly FirebaseAuthClient _auth = new(new FirebaseAuthConfig
    {
        ApiKey = ApiKey,
        AuthDomain = "era-database-d661b.firebaseapp.com",
        Providers = new FirebaseAuthProvider[] { new EmailProvider() }
    });

    FirebaseClient _db = null!;
    IDisposable? _listener;
    IDisposable? _statusListener;

    public string Role { get; private set; } = "";
    public string Uid { get; private set; } = "";
    public string Email { get; private set; } = "";
    public string Name { get; private set; } = "";
    public string StudentId { get; private set; } = "";
    IDisposable? _nurseStatusListener;

    public static event Action? ReportReceived;   // staff phone: new report arrived
    public static event Action? StatusChanged;    // student phone: a status changed

    readonly HashSet<string> _seenReports = new();

    static (string Channel, string Sound) SoundFor(string urgency)
    {
        if (urgency.Contains("High", StringComparison.OrdinalIgnoreCase))
            return ("alert_high", "alert_high");
        if (urgency.Contains("Medium", StringComparison.OrdinalIgnoreCase))
            return ("alert_medium", "alert_medium");
        return ("alert_low", "alert_low");
    }

    public async Task<string> LoginAsync(string email, string password)
    {
        var cred = await _auth.SignInWithEmailAndPasswordAsync(email, password);
        Uid = cred.User.Uid;
        Email = (cred.User.Info.Email ?? "").Trim().ToLowerInvariant();
        var user = cred.User;

        _db = new FirebaseClient(DbUrl, new FirebaseOptions
        {
            AuthTokenAsyncFactory = () => user.GetIdTokenAsync()
        });

        string local = Email.Split('@')[0];
        int dot = local.LastIndexOf('.');
        if (dot > 0)
        {
            string surname = local[..dot].Replace('.', ' ').Replace('-', ' ');
            Name = CultureInfo.CurrentCulture.TextInfo.ToTitleCase(surname);
            string digits = new string(local[(dot + 1)..].Where(char.IsDigit).ToArray());
            StudentId = digits.Length >= 6 ? digits[^6..] : digits;
        }
        else
        {
            Name = CultureInfo.CurrentCulture.TextInfo.ToTitleCase(local);
            StudentId = "";
        }

        var raw = await _db.Child("users").Child(Uid).Child("role").OnceSingleAsync<string>();
        Role = (raw ?? "").Trim().ToLowerInvariant();
        try
        {
            var saved = await GetHealthProfileAsync(StudentId);
            if (!string.IsNullOrWhiteSpace(saved?.FullName)) Name = saved!.FullName.Trim();
        }
        catch { }
        PrototypeReportStore.SetCurrentStudent(StudentId, Name);
        try
        {
            var saved = await GetHealthProfileAsync(StudentId);
            if (!string.IsNullOrWhiteSpace(saved?.FullName)) Name = saved!.FullName.Trim();
        }
        catch { }
        PrototypeReportStore.SetCurrentStudent(StudentId, Name);
        return Role;
    }

    static IncidentReportRecord AddRemoteReport(string key, Report r)
    {
        IncidentReportRecord record = PrototypeReportStore.AddReport(
            r.Type, r.Urgency, r.Building, r.Room, r.Details, r.PhotoFileName,
            studentName: r.StudentName, studentId: r.StudentId);

        record.FirebaseKey = key;

        if (!string.IsNullOrWhiteSpace(r.ReferenceId))
        {
            record.Id = r.ReferenceId;
            PrototypeReportStore.EnsureNextReferenceAbove(r.ReferenceId);
        }

        DateTimeOffset created = DateTimeOffset.FromUnixTimeMilliseconds(r.CreatedAt).ToLocalTime();
        string time = created.ToString("h:mm tt", CultureInfo.GetCultureInfo("en-US"));
        double days = (DateTime.Now.Date - created.Date).TotalDays;
        string day = days < 1 ? "Today" : created.ToString("MMM d", CultureInfo.GetCultureInfo("en-US"));
        record.TimeText = $"{day} - {time}";
        record.DotTimeText = $"{day} · {time}";
        record.DateGroup = days < 1 ? "Today" : days < 7 ? "This week" : "This month";

        record.Timeline.Clear();
        record.Timeline.Add(new IncidentTimelineEntry(record.DotTimeText,
            $"Emergency alert submitted by {r.StudentName} ({r.StudentId})."));
        return record;
    }

    static bool ApplyStatus(IncidentReportRecord record, ReportStatusUpdate u)
    {
        if (string.IsNullOrWhiteSpace(u.Status)) return false;
        if (string.Equals(record.Status, u.Status, StringComparison.Ordinal)
            && record.Stage == u.Stage) return false;

        record.Status = u.Status;
        record.Stage = u.Stage;
        record.AcknowledgedBy = u.AcknowledgedBy ?? "";
        record.AssignedResponder = string.IsNullOrWhiteSpace(u.AssignedResponder)
            ? "Unassigned" : u.AssignedResponder;

        DateTimeOffset when = u.UpdatedAt > 0
            ? DateTimeOffset.FromUnixTimeMilliseconds(u.UpdatedAt).ToLocalTime()
            : DateTimeOffset.Now;
        string time = when.ToString("h:mm tt", CultureInfo.GetCultureInfo("en-US"));
        record.Timeline.Add(new IncidentTimelineEntry(
            $"Today · {time}", $"Status updated to \"{u.Status}\"."));
        return true;
    }

    public string Initials => InitialsOf(Name);

    public static string InitialsOf(string name)
    {
        var parts = (name ?? "").Split(' ', StringSplitOptions.RemoveEmptyEntries);
        if (parts.Length == 0) return "?";
        if (parts.Length == 1) return parts[0][..1].ToUpperInvariant();
        return (parts[0][..1] + parts[^1][..1]).ToUpperInvariant();
    }

    public Task SaveHealthProfileAsync(StudentHealthProfile p)
    {
        if (string.IsNullOrEmpty(StudentId)) throw new InvalidOperationException("No student ID.");
        p.UpdatedAt = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
        if (!string.IsNullOrWhiteSpace(p.FullName)) Name = p.FullName.Trim();
        PrototypeReportStore.SetCurrentStudent(StudentId, Name);
        return _db.Child("studentHealth").Child(StudentId).PutAsync(p);
    }

    public async Task<StudentHealthProfile?> GetHealthProfileAsync(string studentId)
    {
        if (string.IsNullOrWhiteSpace(studentId)) return null;
        return await _db.Child("studentHealth").Child(studentId).OnceSingleAsync<StudentHealthProfile>();
    }
    public async Task<string> SendReportAsync(Report r)
    {
        r.CreatedAt = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
        var result = await _db.Child("reports").PostAsync(r);
        return result.Key;
    }
    public async Task LoadStudentReportsAsync()
    {
        var all = await _db.Child("reports").OnceAsync<Report>();
        var statuses = await _db.Child("reportStatus").OnceAsync<ReportStatusUpdate>();

        foreach (var item in all)
        {
            Report? r = item.Object;
            if (r == null) continue;
            if (!string.Equals(r.StudentId, StudentId, StringComparison.OrdinalIgnoreCase)) continue;
            if (PrototypeReportStore.Reports.Any(x => x.FirebaseKey == item.Key)) continue;
            AddRemoteReport(item.Key, r);
        }

        foreach (var s in statuses)
        {
            if (s.Object == null) continue;
            var record = PrototypeReportStore.Reports.FirstOrDefault(x => x.FirebaseKey == s.Key);
            if (record != null) ApplyStatus(record, s.Object);
        }

        StatusChanged?.Invoke();
    }

    public async Task StartStudentStatusListenerAsync()
    {
        await LocalNotificationCenter.Current.RequestNotificationPermission();

        _statusListener?.Dispose();
        _statusListener = _db.Child("reportStatus").AsObservable<ReportStatusUpdate>().Subscribe(e =>
        {
            if (e.Object == null) return;
            var u = e.Object;

            MainThread.BeginInvokeOnMainThread(async () =>
            {
                var record = PrototypeReportStore.Reports.FirstOrDefault(x => x.FirebaseKey == e.Key);
                if (record == null) return;
                if (!ApplyStatus(record, u)) return;

                StatusChanged?.Invoke();

                await LocalNotificationCenter.Current.Show(new NotificationRequest
                {
                    NotificationId = Random.Shared.Next(),
                    Title = "Report update",
                    Description = $"{record.Title}: {u.Status}"
                });
            });
        });
    }

    public async Task StartNurseListenerAsync()
    {
        await LocalNotificationCenter.Current.RequestNotificationPermission();

        var existing = await _db.Child("reports").OnceAsync<Report>();
        var statuses = await _db.Child("reportStatus").OnceAsync<ReportStatusUpdate>();

        foreach (var item in existing)
        {
            if (item.Object == null || !_seenReports.Add(item.Key)) continue;
            if (PrototypeReportStore.Reports.Any(x => x.FirebaseKey == item.Key)) continue;
            AddRemoteReport(item.Key, item.Object);
        }

        foreach (var s in statuses)
        {
            if (s.Object == null) continue;
            var record = PrototypeReportStore.Reports.FirstOrDefault(x => x.FirebaseKey == s.Key);
            if (record != null) ApplyStatus(record, s.Object);
        }

        ReportReceived?.Invoke();

        _listener?.Dispose();
        _listener = _db.Child("reports").AsObservable<Report>().Subscribe(e =>
        {
            if (e.Object == null || !_seenReports.Add(e.Key)) return;
            var r = e.Object;

            MainThread.BeginInvokeOnMainThread(async () =>
            {
                AddRemoteReport(e.Key, r);
                ReportReceived?.Invoke();

                var (channel, sound) = SoundFor(r.Urgency ?? "");
                await LocalNotificationCenter.Current.Show(new NotificationRequest
                {
                    NotificationId = Random.Shared.Next(),
                    Title = $"{r.Urgency} urgency report",
                    Description = $"{r.StudentName}: {r.Type}",
                    ReturningData = e.Key,
                    Sound = DeviceInfo.Platform == DevicePlatform.Android ? sound : sound + ".wav",
                    Android = new AndroidOptions { ChannelId = channel }
                });
            });
        });

        _nurseStatusListener?.Dispose();
        _nurseStatusListener = _db.Child("reportStatus").AsObservable<ReportStatusUpdate>().Subscribe(e =>
        {
            if (e.Object == null) return;
            var u = e.Object;

            MainThread.BeginInvokeOnMainThread(() =>
            {
                var record = PrototypeReportStore.Reports.FirstOrDefault(x => x.FirebaseKey == e.Key);
                if (record == null) return;
                if (ApplyStatus(record, u))
                {
                    ReportReceived?.Invoke();
                    StatusChanged?.Invoke();
                }
            });
        });
    }

    public async Task PushStatusAsync(IncidentReportRecord report)
    {
        if (_db == null || string.IsNullOrEmpty(report.FirebaseKey)) return;
        try
        {
            await _db.Child("reportStatus").Child(report.FirebaseKey).PutAsync(new ReportStatusUpdate
            {
                Status = report.Status,
                Stage = report.Stage,
                AcknowledgedBy = report.AcknowledgedBy,
                AssignedResponder = report.AssignedResponder,
                UpdatedAt = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds()
            });
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine(ex.Message);
        }
    }

    public class PhotoData
    {
        public string Data { get; set; } = "";
    }

    public Task UploadPhotoAsync(string reportKey, byte[] jpeg)
        => _db.Child("photos").Child(reportKey)
              .PutAsync(new PhotoData { Data = Convert.ToBase64String(jpeg) });

    public async Task<byte[]?> GetPhotoAsync(string reportKey)
    {
        var photo = await _db.Child("photos").Child(reportKey).OnceSingleAsync<PhotoData>();
        return string.IsNullOrEmpty(photo?.Data) ? null : Convert.FromBase64String(photo.Data);
    }
}