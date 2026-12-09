using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Microsoft.Maui.Controls;
using Microsoft.Maui.Graphics;

namespace ERA
{
    // In-memory data only. It is cleared when the app process restarts.
    public static class PrototypeReportStore
    {
        private static int _nextReferenceNumber = 8266;

        public static string ActiveStudentId { get; private set; } = string.Empty;
        public static string ActiveStudentName { get; private set; } = string.Empty;

        public static List<IncidentReportRecord> Reports { get; } = new()
        {

        };

        public static void SetCurrentStudent(string studentId)
        {
            ActiveStudentId = (studentId ?? string.Empty).Trim();
            IncidentReportRecord? matchingReport = Reports.FirstOrDefault(
                report => string.Equals(report.StudentId, ActiveStudentId, StringComparison.OrdinalIgnoreCase));
            ActiveStudentName = matchingReport?.StudentName ?? "Student";
        }
        public static void EnsureNextReferenceAbove(string referenceId)
        {
            string digits = new string((referenceId ?? "").Where(char.IsDigit).ToArray());
            if (int.TryParse(digits, out int n) && n >= _nextReferenceNumber)
                _nextReferenceNumber = n + 14;
        }

        public static void SetCurrentStudent(string studentId, string studentName)
        {
            ActiveStudentId = (studentId ?? string.Empty).Trim();
            ActiveStudentName = (studentName ?? string.Empty).Trim();
        }

        public static List<IncidentReportRecord> GetReportsForCurrentStudent()
        {
            return Reports
                .Where(report => string.Equals(report.StudentId, ActiveStudentId, StringComparison.OrdinalIgnoreCase))
                .ToList();
        }

        public static bool TryCancelReportForCurrentStudent(string reportId)
        {
            IncidentReportRecord? report = Reports.FirstOrDefault(item =>
                string.Equals(item.Id, reportId, StringComparison.OrdinalIgnoreCase)
                && string.Equals(item.StudentId, ActiveStudentId, StringComparison.OrdinalIgnoreCase));

            if (report is null || !report.CanStudentCancel)
                return false;

            string time = DateTime.Now.ToString("h:mm tt", CultureInfo.GetCultureInfo("en-US"));
            report.Status = "Cancelled";
            report.Timeline.Add(new IncidentTimelineEntry(
                $"Today · {time}",
                $"Report cancelled by {ActiveStudentName} before a responder started assistance."));
            return true;
        }

        public static IncidentReportRecord AddReport(
            string title,
            string priority,
            string building,
            string room,
            string details,
            string photoFileName,
            string photoFilePath = "",
            string? studentName = null,
            string? studentId = null)
        {
            string who = string.IsNullOrWhiteSpace(studentName) ? ActiveStudentName : studentName.Trim();
            string whoId = string.IsNullOrWhiteSpace(studentId) ? ActiveStudentId : studentId.Trim();
            string time = DateTime.Now.ToString("h:mm tt", CultureInfo.GetCultureInfo("en-US"));

            var report = new IncidentReportRecord
            {
                Id = $"CC-{_nextReferenceNumber}",
                StudentId = whoId,
                StudentName = who,
                Title = title,
                Category = title,
                AssignedResponder = "Unassigned",
                TimeText = $"Today - {time}",
                DotTimeText = $"Today · {time}",
                DateGroup = "Today",
                Building = building,
                Room = room,
                Priority = priority,
                Details = string.IsNullOrWhiteSpace(details)
                    ? "Campus alert submitted via Emergency Assistant."
                    : details.Trim(),
                PhotoFileName = photoFileName ?? string.Empty,
                PhotoFilePath = photoFilePath ?? string.Empty,
                Status = "New",
                Stage = 0,
                Timeline =
                {
                    new($"Today · {time}", $"Emergency alert submitted by {who} ({whoId}).")
                }
            };

            _nextReferenceNumber += 14;
            Reports.Insert(0, report);
            return report;
        }
    }

    public sealed class IncidentReportRecord
    {
        public string Id { get; set; } = string.Empty;
        public string FirebaseKey { get; set; } = string.Empty;
        public string StudentId { get; set; } = string.Empty;
        public string StudentName { get; set; } = string.Empty;
        public string Title { get; set; } = string.Empty;
        public string Category { get; set; } = string.Empty;
        public string AssignedResponder { get; set; } = string.Empty;
        public string AcknowledgedBy { get; set; } = string.Empty;
        public string TimeText { get; set; } = string.Empty;
        public string DotTimeText { get; set; } = string.Empty;
        public string DateGroup { get; set; } = "Today";
        public string Building { get; set; } = string.Empty;
        public string Room { get; set; } = string.Empty;
        public string Priority { get; set; } = string.Empty;
        public string Details { get; set; } = string.Empty;
        public string PhotoFileName { get; set; } = string.Empty;
        public string PhotoFilePath { get; set; } = string.Empty;
        public string Status { get; set; } = string.Empty;
        public int Stage { get; set; }
        public IncidentMedicalRecord? MedicalRecord { get; set; }
        public List<IncidentTimelineEntry> Timeline { get; set; } = new();
        public IncidentResponseDocumentation NurseResponseDocumentation { get; set; } = new();
        public IncidentResponseDocumentation SecurityResponseDocumentation { get; set; } = new();

        public bool HasRoom => !string.IsNullOrWhiteSpace(Room);
        public bool HasPhoto => !string.IsNullOrWhiteSpace(PhotoFileName) || !string.IsNullOrWhiteSpace(PhotoFilePath);
        public bool CanAcknowledge => string.Equals(Status, "New", StringComparison.OrdinalIgnoreCase);
        public bool IsCancelled => string.Equals(Status, "Cancelled", StringComparison.OrdinalIgnoreCase);
        public bool CanStudentCancel => CanAcknowledge
            && Stage == 0
            && (string.IsNullOrWhiteSpace(AssignedResponder)
                || string.Equals(AssignedResponder, "Unassigned", StringComparison.OrdinalIgnoreCase));
        public string CancellationHint => CanStudentCancel
            ? "You can cancel before a responder starts."
            : IsCancelled
                ? "Cancelled; kept here for your reference."
                : "Cancellation is unavailable after a responder starts.";
        public bool IsOpen => !string.Equals(Status, "Resolved", StringComparison.OrdinalIgnoreCase)
            && !string.Equals(Status, "Closed", StringComparison.OrdinalIgnoreCase)
            && !IsCancelled;

        public Color StatusColor => Status switch
        {
            "New" => Color.FromArgb("#D32F2F"),
            "Acknowledged" => Color.FromArgb("#FFF4E5"),
            "Responding" => Color.FromArgb("#232F3E"),
            "Assistance provided" => Color.FromArgb("#37475A"),
            "Resolved" => Color.FromArgb("#D4EDDA"),
            "Closed" => Color.FromArgb("#EAEDED"),
            "Cancelled" => Color.FromArgb("#EAEDED"),
            _ => Color.FromArgb("#37475A")
        };

        public Color StatusTextColor => Status switch
        {
            "Acknowledged" => Color.FromArgb("#232F3E"),
            "Resolved" => Color.FromArgb("#155724"),
            "Closed" => Color.FromArgb("#37475A"),
            "Cancelled" => Color.FromArgb("#37475A"),
            _ => Colors.White
        };

        public Brush StatusBrush => new SolidColorBrush(StatusColor);

        public string StatusBadge => IsCancelled
            ? "Cancelled"
            : Status switch
            {
                "New" => "Report submitted",
                "Acknowledged" => "Received by clinic",
                "Responding" => "Responder on the way",
                "Assistance provided" => "Assistance provided",
                "Resolved" => "Resolved",
                "Closed" => "Closed",
                _ => "Report submitted"
            };
    }

    public sealed class IncidentMedicalRecord
    {
        public string TimeProvided { get; set; } = string.Empty;
        public string StudentCondition { get; set; } = string.Empty;
        public string AssistanceGiven { get; set; } = string.Empty;
        public string ReferralNeeded { get; set; } = string.Empty;
        public string RecordedBy { get; set; } = string.Empty;
    }

    public sealed class IncidentTimelineEntry
    {
        public IncidentTimelineEntry() { }
        public IncidentTimelineEntry(string time, string text)
        {
            Time = time;
            Text = text;
        }

        public string Time { get; set; } = string.Empty;
        public string Text { get; set; } = string.Empty;
    }

    public sealed class IncidentResponseDocumentation
    {
        public string AcknowledgementReason { get; set; } = string.Empty;
        public string AssistanceProvided { get; set; } = string.Empty;
        public string ResolutionNeeds { get; set; } = string.Empty;
    }
}