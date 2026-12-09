using System.Collections.Generic;

namespace ERA;

/// <summary>
/// Local in-memory staff portal directories copied from the ERA HTML prototype.
/// This is sample UI data only, not a secure record store.
/// </summary>
public static class StaffPortalStore
{
    public static IReadOnlyList<string> StudentCourses { get; } = new[]
    {
        "Information Technology",
        "Computer Science",
        "Computer Engineering",
        "Tourism Management",
        "Culinary Management",
        "Multimedia Arts",
        "Business Administration"
    };

    public static IReadOnlyList<string> StudentStrands { get; } = new[]
    {
        "Hospitality and Tourism - Culinary Arts (HTCUA)",
        "Hospitality and Tourism - Tourism Operations (HTTO)",
        "Arts, Social Sciences and Humanities (ASSH)",
        "Business and Entrepreneurship (B&E)",
        "Science, Technology, Engineering, and Mathematics - Engineering, Technology, and Mathematics (STEM - ETM)",
        "ICT Support and Computer Programming Technologies (ICT- SCPT)"
    };

    public static List<StaffStudentRecord> Students { get; } = new()
    {

    };

    public static List<StaffProfessorRecord> Professors { get; } = new();

}

public sealed class StaffStudentRecord
{
    public string StudentId { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string Program { get; set; } = string.Empty;
    public string ProgramType { get; set; } = "strand";
    public bool Active { get; set; } = true;
    public string BloodType { get; set; } = "Not documented";
    public string KnownAllergies { get; set; } = "Not documented";
    public string MedicalConditions { get; set; } = "No condition documented";
    public string GuardianName { get; set; } = "Not documented";
    public string GuardianPhone { get; set; } = "Not documented";
}

public sealed class StaffProfessorRecord
{
    public string ProfessorId { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string Title { get; set; } = "Professor";
    public string Department { get; set; } = string.Empty;
    public string CoursesTaught { get; set; } = string.Empty;
    public string WorkEmail { get; set; } = string.Empty;
    public string WorkPhone { get; set; } = string.Empty;
    public string Office { get; set; } = string.Empty;
    public bool Active { get; set; } = true;
    public string BloodType { get; set; } = "Not documented";
    public string KnownAllergies { get; set; } = "Not documented";
    public string MedicalConditions { get; set; } = "No condition documented";
    public string EmergencyContactName { get; set; } = "Not documented";
    public string EmergencyContactPhone { get; set; } = "Not documented";
}

