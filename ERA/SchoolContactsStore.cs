using System.Collections.Generic;

namespace ERA;

/// <summary>
/// Shared in-memory school contacts. Sample values only; verify numbers before use.
/// </summary>
public static class SchoolContactsStore
{
    public static List<SchoolContactRecord> Contacts { get; } = new()
    {
        new("cnt-1", "School nurse / clinic", "Campus health office", "(02) 8812-1001 • Loc. 104", "Mon–Sat • 7:00 AM – 6:00 PM"),
        new("cnt-2", "Campus security", "Security office", "(02) 8812-1002 • Gate 1", "24/7 Campus Duty"),
        new("cnt-3", "Main office", "School reception", "(02) 8812-1000 • Main Lobby", "Mon–Fri • 8:00 AM – 5:00 PM")
    };
}

public sealed record SchoolContactRecord(
    string Id,
    string Name,
    string Subtitle,
    string Phone,
    string Availability);
