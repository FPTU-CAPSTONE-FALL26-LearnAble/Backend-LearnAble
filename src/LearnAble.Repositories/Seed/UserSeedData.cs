using LearnAble.BE.Repositories.Entities;
using LearnAble.BE.Repositories.Enums;

namespace LearnAble.BE.Repositories.Seed;

public static class UserSeedData
{

    private const string SeedPasswordHash = "$2a$11$ncvzqT1trSKoYBp.uaifVO85Fq2EZTKud2c8S1LG6fg5H57Hpnh0W";

    private static readonly DateTimeOffset SeedCreatedAt = new(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);

    public static List<AppUser> GetSeedUsers()
    {
        var users = new List<AppUser>
        {
        new AppUser
        {
            UserId = Guid.Parse("11111111-0000-0000-0000-000000000001"),
            UniversityId = SeedIds.Universities[0],
            UserCode = "ADMIN001",
            FullName = "University Staff",
            DateOfBirth = new DateOnly(1990, 1, 1),
            Gender = "Other",
            Phone = "0900000001",
            Email = "admin@learnable.edu.vn",
            PasswordHash = SeedPasswordHash,
            Role = UserRole.Staff,
            Status = UserStatus.Active,
            CreatedAt = SeedCreatedAt,
            UpdatedAt = SeedCreatedAt
        },

        // 3 Lecturer
        new AppUser
        {
            UserId = Guid.Parse("22222222-0000-0000-0000-000000000001"),
            UniversityId = SeedIds.Universities[0],
            UserCode = "LEC0001",
            FullName = "Lecturer One",
            DateOfBirth = new DateOnly(1985, 3, 12),
            Gender = "Male",
            Phone = "0900000011",
            Email = "lecturer1@learnable.edu.vn",
            PasswordHash = SeedPasswordHash,
            Role = UserRole.Lecturer,
            Status = UserStatus.Active,
            CreatedAt = SeedCreatedAt,
            UpdatedAt = SeedCreatedAt
        },
        new AppUser
        {
            UserId = Guid.Parse("22222222-0000-0000-0000-000000000002"),
            UserCode = "LEC0002",
            FullName = "Lecturer Two",
            DateOfBirth = new DateOnly(1988, 7, 20),
            Gender = "Female",
            Phone = "0900000012",
            Email = "lecturer2@learnable.edu.vn",
            PasswordHash = SeedPasswordHash,
            Role = UserRole.Lecturer,
            Status = UserStatus.Active,
            CreatedAt = SeedCreatedAt,
            UpdatedAt = SeedCreatedAt
        },
        new AppUser
        {
            UserId = Guid.Parse("22222222-0000-0000-0000-000000000003"),
            UserCode = "LEC0003",
            FullName = "Lecturer Three",
            DateOfBirth = new DateOnly(1982, 11, 5),
            Gender = "Male",
            Phone = "0900000013",
            Email = "lecturer3@learnable.edu.vn",
            PasswordHash = SeedPasswordHash,
            Role = UserRole.Lecturer,
            Status = UserStatus.Active,
            CreatedAt = SeedCreatedAt,
            UpdatedAt = SeedCreatedAt
        },

        new AppUser { UserId = Guid.Parse("22222222-0000-0000-0000-000000000004"), UserCode = "LEC0004", FullName = "Lecturer Four", DateOfBirth = new DateOnly(1980, 2, 14), Gender = "Female", Phone = "0900000014", Email = "lecturer4@learnable.edu.vn", PasswordHash = SeedPasswordHash, Role = UserRole.Lecturer, Status = UserStatus.Active, CreatedAt = SeedCreatedAt, UpdatedAt = SeedCreatedAt },
        new AppUser { UserId = Guid.Parse("22222222-0000-0000-0000-000000000005"), UserCode = "LEC0005", FullName = "Lecturer Five", DateOfBirth = new DateOnly(1983, 6, 9), Gender = "Male", Phone = "0900000015", Email = "lecturer5@learnable.edu.vn", PasswordHash = SeedPasswordHash, Role = UserRole.Lecturer, Status = UserStatus.Active, CreatedAt = SeedCreatedAt, UpdatedAt = SeedCreatedAt },
        new AppUser { UserId = Guid.Parse("22222222-0000-0000-0000-000000000006"), UserCode = "LEC0006", FullName = "Lecturer Six", DateOfBirth = new DateOnly(1987, 10, 30), Gender = "Female", Phone = "0900000016", Email = "lecturer6@learnable.edu.vn", PasswordHash = SeedPasswordHash, Role = UserRole.Lecturer, Status = UserStatus.Active, CreatedAt = SeedCreatedAt, UpdatedAt = SeedCreatedAt },
        new AppUser { UserId = Guid.Parse("22222222-0000-0000-0000-000000000007"), UserCode = "LEC0007", FullName = "Lecturer Seven", DateOfBirth = new DateOnly(1979, 4, 22), Gender = "Male", Phone = "0900000017", Email = "lecturer7@learnable.edu.vn", PasswordHash = SeedPasswordHash, Role = UserRole.Lecturer, Status = UserStatus.Active, CreatedAt = SeedCreatedAt, UpdatedAt = SeedCreatedAt },
        new AppUser { UserId = Guid.Parse("22222222-0000-0000-0000-000000000008"), UserCode = "LEC0008", FullName = "Lecturer Eight", DateOfBirth = new DateOnly(1990, 8, 3), Gender = "Female", Phone = "0900000018", Email = "lecturer8@learnable.edu.vn", PasswordHash = SeedPasswordHash, Role = UserRole.Lecturer, Status = UserStatus.Active, CreatedAt = SeedCreatedAt, UpdatedAt = SeedCreatedAt },
        new AppUser { UserId = Guid.Parse("22222222-0000-0000-0000-000000000009"), UserCode = "LEC0009", FullName = "Lecturer Nine", DateOfBirth = new DateOnly(1984, 12, 17), Gender = "Male", Phone = "0900000019", Email = "lecturer9@learnable.edu.vn", PasswordHash = SeedPasswordHash, Role = UserRole.Lecturer, Status = UserStatus.Active, CreatedAt = SeedCreatedAt, UpdatedAt = SeedCreatedAt },
        new AppUser { UserId = Guid.Parse("22222222-0000-0000-0000-000000000010"), UserCode = "LEC0010", FullName = "Lecturer Ten", DateOfBirth = new DateOnly(1986, 1, 25), Gender = "Female", Phone = "0900000020", Email = "lecturer10@learnable.edu.vn", PasswordHash = SeedPasswordHash, Role = UserRole.Lecturer, Status = UserStatus.Active, CreatedAt = SeedCreatedAt, UpdatedAt = SeedCreatedAt },
        new AppUser { UserId = Guid.Parse("22222222-0000-0000-0000-000000000011"), UserCode = "LEC0011", FullName = "Lecturer Eleven", DateOfBirth = new DateOnly(1981, 7, 11), Gender = "Male", Phone = "0900000021", Email = "lecturer11@learnable.edu.vn", PasswordHash = SeedPasswordHash, Role = UserRole.Lecturer, Status = UserStatus.Active, CreatedAt = SeedCreatedAt, UpdatedAt = SeedCreatedAt },

        // 11 Student
        new AppUser { UserId = Guid.Parse("33333333-0000-0000-0000-000000000001"), UserCode = "SE1234", FullName = "Dinh Van Noi", DateOfBirth = new DateOnly(2003, 2, 1), Gender = "Male", Phone = "0900000101", Email = "student1@learnable.edu.vn", PasswordHash = SeedPasswordHash, Role = UserRole.Student, Status = UserStatus.Active, CreatedAt = SeedCreatedAt, UpdatedAt = SeedCreatedAt },
        new AppUser { UserId = Guid.Parse("33333333-0000-0000-0000-000000000002"), UserCode = "SE1224", FullName = "Tran Quoc Toan", DateOfBirth = new DateOnly(2003, 4, 3), Gender = "Female", Phone = "0900000102", Email = "student2@learnable.edu.vn", PasswordHash = SeedPasswordHash, Role = UserRole.Student, Status = UserStatus.Active, CreatedAt = SeedCreatedAt, UpdatedAt = SeedCreatedAt },
        new AppUser { UserId = Guid.Parse("33333333-0000-0000-0000-000000000003"), UserCode = "SE1237", FullName = "Pasan Nguyen", DateOfBirth = new DateOnly(2002, 6, 15), Gender = "Male", Phone = "0900000103", Email = "student3@learnable.edu.vn", PasswordHash = SeedPasswordHash, Role = UserRole.Student, Status = UserStatus.Active, CreatedAt = SeedCreatedAt, UpdatedAt = SeedCreatedAt },
        new AppUser { UserId = Guid.Parse("33333333-0000-0000-0000-000000000004"), UserCode = "SE1245", FullName = "Ronal Do", DateOfBirth = new DateOnly(2003, 9, 22), Gender = "Female", Phone = "0900000104", Email = "student4@learnable.edu.vn", PasswordHash = SeedPasswordHash, Role = UserRole.Student, Status = UserStatus.Active, CreatedAt = SeedCreatedAt, UpdatedAt = SeedCreatedAt },
        new AppUser { UserId = Guid.Parse("33333333-0000-0000-0000-000000000005"), UserCode = "SE1285", FullName = "Ankara Messi", DateOfBirth = new DateOnly(2004, 1, 30), Gender = "Male", Phone = "0900000105", Email = "student5@learnable.edu.vn", PasswordHash = SeedPasswordHash, Role = UserRole.Student, Status = UserStatus.Active, CreatedAt = SeedCreatedAt, UpdatedAt = SeedCreatedAt },
        new AppUser { UserId = Guid.Parse("33333333-0000-0000-0000-000000000006"), UserCode = "SE1184", FullName = "Nguyen Van Muoi", DateOfBirth = new DateOnly(2002, 12, 8), Gender = "Female", Phone = "0900000106", Email = "student6@learnable.edu.vn", PasswordHash = SeedPasswordHash, Role = UserRole.Student, Status = UserStatus.Active, CreatedAt = SeedCreatedAt, UpdatedAt = SeedCreatedAt },
        new AppUser { UserId = Guid.Parse("33333333-0000-0000-0000-000000000007"), UserCode = "SE1214", FullName = "Great Alexander", DateOfBirth = new DateOnly(2003, 5, 17), Gender = "Male", Phone = "0900000107", Email = "student7@learnable.edu.vn", PasswordHash = SeedPasswordHash, Role = UserRole.Student, Status = UserStatus.Active, CreatedAt = SeedCreatedAt, UpdatedAt = SeedCreatedAt },
        new AppUser { UserId = Guid.Parse("33333333-0000-0000-0000-000000000008"), UserCode = "SE1431", FullName = "Nguyen Phuong Hang", DateOfBirth = new DateOnly(2004, 3, 25), Gender = "Female", Phone = "0900000108", Email = "student8@learnable.edu.vn", PasswordHash = SeedPasswordHash, Role = UserRole.Student, Status = UserStatus.Active, CreatedAt = SeedCreatedAt, UpdatedAt = SeedCreatedAt },
        new AppUser { UserId = Guid.Parse("33333333-0000-0000-0000-000000000009"), UserCode = "SE1291", FullName = "Donal Trump", DateOfBirth = new DateOnly(2003, 8, 11), Gender = "Male", Phone = "0900000109", Email = "student9@learnable.edu.vn", PasswordHash = SeedPasswordHash, Role = UserRole.Student, Status = UserStatus.Active, CreatedAt = SeedCreatedAt, UpdatedAt = SeedCreatedAt },
        new AppUser { UserId = Guid.Parse("33333333-0000-0000-0000-000000000010"), UserCode = "SE1223", FullName = "Student Ten", DateOfBirth = new DateOnly(2002, 10, 2), Gender = "Female", Phone = "0900000110", Email = "student10@learnable.edu.vn", PasswordHash = SeedPasswordHash, Role = UserRole.Student, Status = UserStatus.Active, CreatedAt = SeedCreatedAt, UpdatedAt = SeedCreatedAt },
        new AppUser { UserId = Guid.Parse("33333333-0000-0000-0000-000000000011"), UserCode = "SE1299", FullName = "Student Eleven", DateOfBirth = new DateOnly(2003, 11, 19), Gender = "Male", Phone = "0900000111", Email = "student11@learnable.edu.vn", PasswordHash = SeedPasswordHash, Role = UserRole.Student, Status = UserStatus.Active, CreatedAt = SeedCreatedAt, UpdatedAt = SeedCreatedAt },
        };

        foreach (var user in users)
        {
            user.UniversityId = SeedIds.Universities[0];
        }

        return users;
    }
}
