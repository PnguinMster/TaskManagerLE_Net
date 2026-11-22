namespace TaskManagerLE.Data;

// The "SeedAdmin" config section (kept in user-secrets), bound by UserSeeder.
// Nullable because any of the values may be missing; UserSeeder skips seeding in that case.
public class SeedAdminOptions
{
    public const string SectionName = "SeedAdmin";

    public string? UserName { get; set; }
    public string? Email { get; set; }
    public string? Password { get; set; }
}
