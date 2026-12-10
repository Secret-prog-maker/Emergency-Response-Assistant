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
using Firebase.Database.Streaming;

public class ReportStatusUpdate
{
    public string Status { get; set; } = "";
    public int Stage { get; set; }
    public string AcknowledgedBy { get; set; } = "";
    public string AssignedResponder { get; set; } = "";
    public long UpdatedAt { get; set; }
}

public class AccountStatus
{
    public string State { get; set; } = "active";   // active, disabled, locked
    public string Reason { get; set; } = "";
    public long DisabledUntil { get; set; }
    public int Strikes { get; set; }
    public long StrikeAt { get; set; }
    public string StudentName { get; set; } = "";
    public string UpdatedBy { get; set; } = "";
    public long UpdatedAt { get; set; }
}

public class ContactDto
{
    public string Name { get; set; } = "";
    public string Subtitle { get; set; } = "";
    public string Phone { get; set; } = "";
    public string Availability { get; set; } = "";
}

public class UserRecord
{
    public string Role { get; set; } = "";
    public string Email { get; set; } = "";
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

    // ---- report limits (test values) ----
    const long WindowMs = 600_000L;          // counting window (real: 3_600_000L = 1 hour)
    const long CooldownMs = 15_000L;         // wait before the 3rd/4th report (real: 300_000L = 5 min)
    const double TempDisableMinutes = 0.25;  // automatic temporary disable (real: 5)
    const long StrikeMemoryMs = 3_600_000L;  // a temporary disable is remembered for 1 hour

    readonly FirebaseAuthClient _auth = new(new FirebaseAuthConfig
    {
        ApiKey = ApiKey,
        AuthDomain = "era-database-d661b.firebaseapp.com",
        Providers = new FirebaseAuthProvider[] { new EmailProvider() }
    });

    FirebaseClient _db = null!;
    IDisposable? _listener;
    IDisposable? _statusListener;
    IDisposable? _nurseStatusListener;

    public string Role { get; private set; } = "";
    public string Uid { get; private set; } = "";
    public string Email { get; private set; } = "";
    public string Name { get; private set; } = "";
    public string StudentId { get; private set; } = "";

    public static event Action? ReportReceived;   // staff phone: new report arrived
    public static event Action? StatusChanged;    // student phone: a status changed

    readonly HashSet<string> _seenReports = new();

    static long NowMs() => DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();

    static string Wait(long ms)
    {
        var t = TimeSpan.FromMilliseconds(Math.Max(0, ms));
        return t.TotalMinutes >= 1 ? $"{(int)t.TotalMinutes} min {t.Seconds} sec" : $"{t.Seconds} sec";
    }

    static bool IsSecurity(string? type) =>
        string.Equals(type, "Security concern", StringComparison.OrdinalIgnoreCase);

    static (string Channel, string Sound) SoundFor(string urgency)
    {
        if (urgency.Contains("High", StringComparison.OrdinalIgnoreCase))
            return ("alert_high", "alert_high");
        if (urgency.Contains("Medium", StringComparison.OrdinalIgnoreCase))
            return ("alert_medium", "alert_medium");
        return ("alert_low", "alert_low");
    }

    // 6 digits after the last dot = student (student.000001@lucena.sti.edu.ph)
    public static bool IsStudentEmail(string email)
    {
        string local = (email ?? "").Split('@')[0];
        int dot = local.LastIndexOf('.');
        if (dot <= 0) return false;
        string after = local[(dot + 1)..];
        return after.Length == 6 && after.All(char.IsDigit);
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

        // remember this account's email so the admin can list it
        try { await _db.Child("users").Child(Uid).PatchAsync(new { email = Email }); }
        catch (Exception ex) { System.Diagnostics.Debug.WriteLine(ex.Message); }

        var raw = await _db.Child("users").Child(Uid).Child("role").OnceSingleAsync<string>();
        Role = (raw ?? "").Trim().ToLowerInvariant();

        if (IsStudentEmail(Email))
        {
            Role = "student";
            if (raw != "student")
            {
                try { await _db.Child("users").Child(Uid).PatchAsync(new { role = "student" }); }
                catch (Exception ex) { System.Diagnostics.Debug.WriteLine(ex.Message); }
            }
        }

        try
        {
            var saved = await GetHealthProfileAsync(StudentId);
            if (!string.IsNullOrWhiteSpace(saved?.FullName)) Name = saved!.FullName.Trim();
        }
        catch { }
        PrototypeReportStore.SetCurrentStudent(StudentId, Name);
        StartContactsListener();
        return Role;
    }

    // ---------- helpers: turn Firebase data into local records ----------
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

    // ---------- Health profile ----------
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

    // ---------- Student phone ----------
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

    // ---------- Staff phone (nurse / security / admin) ----------
    public async Task StartNurseListenerAsync()
    {
        await LocalNotificationCenter.Current.RequestNotificationPermission();
        try { await LoadStudentsAsync(); }
        catch (Exception ex) { System.Diagnostics.Debug.WriteLine(ex.Message); }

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

    IDisposable? _contactsListener;
    public static event Action? ContactsChanged;

    static ContactDto ToDto(SchoolContactRecord c) => new()
    {
        Name = c.Name,
        Subtitle = c.Subtitle,
        Phone = c.Phone,
        Availability = c.Availability
    };

    // First save: copy the built-in contacts into Firebase so none of them disappear
    async Task EnsureContactsSeededAsync()
    {
        var existing = await _db.Child("contacts").OnceAsync<ContactDto>();
        if (existing.Count > 0) return;
        foreach (var c in SchoolContactsStore.Contacts.ToList())
            await _db.Child("contacts").Child(c.Id).PutAsync(ToDto(c));
    }

    public async Task SaveContactAsync(SchoolContactRecord c)
    {
        await EnsureContactsSeededAsync();
        await _db.Child("contacts").Child(c.Id).PutAsync(ToDto(c));
    }
    public async Task LoadContactsAsync()
    {
        var items = await _db.Child("contacts").OnceAsync<ContactDto>();
        if (items.Count == 0) return;

        var list = SchoolContactsStore.Contacts;
        list.Clear();
        foreach (var i in items)
        {
            if (i.Object == null) continue;
            list.Add(new SchoolContactRecord(i.Key, i.Object.Name, i.Object.Subtitle,
                i.Object.Phone, i.Object.Availability));
        }
    }

    public async Task DeleteContactAsync(string id)
    {
        await EnsureContactsSeededAsync();
        await _db.Child("contacts").Child(id).DeleteAsync();
    }

    void StartContactsListener()
    {
        _contactsListener?.Dispose();
        _contactsListener = _db.Child("contacts").AsObservable<ContactDto>().Subscribe(e =>
        {
            MainThread.BeginInvokeOnMainThread(() =>
            {
                var list = SchoolContactsStore.Contacts;
                int idx = list.FindIndex(x => x.Id == e.Key);

                if (e.EventType == FirebaseEventType.Delete || e.Object == null)
                {
                    if (idx >= 0) list.RemoveAt(idx);
                }
                else
                {
                    var d = e.Object;
                    var record = new SchoolContactRecord(e.Key, d.Name, d.Subtitle, d.Phone, d.Availability);
                    if (idx >= 0) list[idx] = record; else list.Add(record);
                }
                ContactsChanged?.Invoke();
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

    // ---------- Photos ----------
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

    // ---------- Student directory for staff ----------
    public Task SaveStudentRecordAsync()
        => _db.Child("students").Child(Uid).PatchAsync(new
        {
            name = Name,
            studentId = StudentId,
            email = Email
        });

    public async Task LoadStudentsAsync()
    {
        StaffStudentRecord GetOrAdd(string id)
        {
            var existing = StaffPortalStore.Students.FirstOrDefault(x => x.StudentId == id);
            if (existing != null) return existing;
            var created = new StaffStudentRecord { StudentId = id, Name = id, Program = "Enrolled students" };
            StaffPortalStore.Students.Add(created);
            return created;
        }

        // students who only logged in (name and ID)
        try
        {
            var basics = await _db.Child("students").OnceAsync<StaffStudentRecord>();
            foreach (var item in basics)
            {
                var b = item.Object;
                if (b == null || string.IsNullOrWhiteSpace(b.StudentId)) continue;
                var s = GetOrAdd(b.StudentId);
                if (!string.IsNullOrWhiteSpace(b.Name)) s.Name = b.Name;
            }
        }
        catch (Exception ex) { System.Diagnostics.Debug.WriteLine(ex.Message); }

        // students who saved a health profile (the key is the student ID)
        var profiles = await _db.Child("studentHealth").OnceAsync<StudentHealthProfile>();
        foreach (var item in profiles)
        {
            var p = item.Object;
            if (p == null) continue;
            var s = GetOrAdd(item.Key);

            if (!string.IsNullOrWhiteSpace(p.FullName)) s.Name = p.FullName.Trim();
            if (!string.IsNullOrWhiteSpace(p.Program))
            {
                s.Program = p.Program;
                s.ProgramType = string.Equals(p.ProgramType, "course", StringComparison.OrdinalIgnoreCase) ? "course" : "strand";
            }
            s.BloodType = string.IsNullOrWhiteSpace(p.BloodType) ? "Not documented" : p.BloodType;
            s.KnownAllergies = string.IsNullOrWhiteSpace(p.Allergies) ? "Not documented" : p.Allergies;
            s.GuardianName = string.IsNullOrWhiteSpace(p.GuardianName) ? "Not documented" : p.GuardianName;
            s.GuardianPhone = string.IsNullOrWhiteSpace(p.GuardianPhone) ? "Not documented" : p.GuardianPhone;

            var conditions = new List<string>();
            if (!string.IsNullOrWhiteSpace(p.Conditions)) conditions.Add(p.Conditions.Trim());
            if (!string.IsNullOrWhiteSpace(p.Medications)) conditions.Add($"Medication: {p.Medications.Trim()}");
            s.MedicalConditions = conditions.Count > 0 ? string.Join(" • ", conditions) : "No condition documented";
        }
    }

    // ---------- Staff accounts (admin) ----------
    public async Task<List<(string Uid, string Email, string Role)>> LoadStaffUsersAsync()
    {
        var items = await _db.Child("users").OnceAsync<UserRecord>();
        return items
            .Where(i => i.Object != null
                && !string.IsNullOrWhiteSpace(i.Object.Email)
                && !IsStudentEmail(i.Object.Email))
            .Select(i => (Uid: i.Key, Email: i.Object.Email, Role: (i.Object.Role ?? "").Trim().ToLowerInvariant()))
            .OrderBy(x => x.Email)
            .ToList();
    }

    public Task SetUserRoleAsync(string uid, string role)
        => _db.Child("users").Child(uid).PatchAsync(new { role });

    // ---------- Account status: disable / lock down / release ----------
    public async Task<AccountStatus> GetAccountStatusAsync(string studentId)
    {
        if (string.IsNullOrWhiteSpace(studentId)) return new AccountStatus();
        var s = await _db.Child("accountStatus").Child(studentId).OnceSingleAsync<AccountStatus>();
        return s ?? new AccountStatus();
    }

    public Task SetAccountStatusAsync(string studentId, string studentName, string state,
        string reason, double minutes, int strikes, string by)
    {
        long now = NowMs();
        return _db.Child("accountStatus").Child(studentId).PutAsync(new AccountStatus
        {
            State = state,
            Reason = reason,
            DisabledUntil = state == "disabled" ? now + (long)(minutes * 60_000) : 0,
            Strikes = strikes,
            StrikeAt = state == "active" ? 0 : now,
            StudentName = studentName,
            UpdatedBy = by,
            UpdatedAt = now
        });
    }

    public async Task<Dictionary<string, AccountStatus>> LoadAccountStatusesAsync()
    {
        var items = await _db.Child("accountStatus").OnceAsync<AccountStatus>();
        return items.Where(i => i.Object != null).ToDictionary(i => i.Key, i => i.Object);
    }

    // null = the student may use the app
    public async Task<string?> GetAccessBlockAsync()
    {
        var s = await GetAccountStatusAsync(StudentId);
        long now = NowMs();
        if (s.State == "locked")
            return "Your account is locked. Please see the school administrator.";
        if (s.State == "disabled" && s.DisabledUntil > now)
            return $"Your account is temporarily disabled. Try again in {Wait(s.DisabledUntil - now)}.";
        return null;
    }

    // ---------- Report limits ----------
    public async Task<(bool Allowed, string Title, string Message, bool WarnAfter)> CheckCanReportAsync(string category)
    {
        const string Emergency = "\n\nIf you are in immediate danger, call your local emergency number.";
        long now = NowMs();
        bool security = IsSecurity(category);

        var status = await GetAccountStatusAsync(StudentId);
        if (status.State == "locked")
            return (false, "Account locked", "Your account is locked. Please see the school administrator." + Emergency, false);
        if (status.State == "disabled" && status.DisabledUntil > now)
            return (false, "Account temporarily disabled", $"Try again in {Wait(status.DisabledUntil - now)}." + Emergency, false);

        var all = await _db.Child("reports").OnceAsync<Report>();
        var mine = all.Select(x => x.Object)
            .Where(r => r != null
                && string.Equals(r.StudentId, StudentId, StringComparison.OrdinalIgnoreCase)
                && now - r.CreatedAt < WindowMs
                && IsSecurity(r.Type) == security)
            .OrderBy(r => r.CreatedAt)
            .ToList();
        int count = mine.Count;

        if (count >= 4)
        {
            int strikes = now - status.StrikeAt < StrikeMemoryMs ? status.Strikes : 0;
            if (strikes >= 1)
            {
                await SetAccountStatusAsync(StudentId, Name, "locked",
                    "Kept reporting after a temporary disable", 0, 2, "System");
                return (false, "Account locked",
                    "Your account has been locked because of repeated reports. Please see the school administrator." + Emergency, false);
            }
            await SetAccountStatusAsync(StudentId, Name, "disabled",
                "Sent too many reports", TempDisableMinutes, 1, "System");
            return (false, "Account temporarily disabled",
                $"You reached the limit of reports. Your account is disabled for {Wait((long)(TempDisableMinutes * 60_000))}." + Emergency, false);
        }

        if (count >= 2)
        {
            long wait = CooldownMs - (now - mine[^1].CreatedAt);
            if (wait > 0)
                return (false, "Please wait",
                    $"You have sent {count} reports recently. You can send another in {Wait(wait)}." + Emergency, false);
        }

        return (true, "", "", count == 1);
    }
}