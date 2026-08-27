using LearnAble.BE.Repositories.Entities;
using LearnAble.BE.Repositories.Enums;

namespace LearnAble.BE.Repositories.Seed;

public static class UserSeedData
{

    private const string SeedPasswordHash = "$2a$11$ncvzqT1trSKoYBp.uaifVO85Fq2EZTKud2c8S1LG6fg5H57Hpnh0W";

    private static readonly DateTime SeedCreatedAt = new(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc);

    public static List<User> GetSeedUsers() => new()
    {
        new User
        {
            UserId = Guid.Parse("11111111-0000-0000-0000-000000000001"),
            FullName = "Admin System",
            Dob = new DateOnly(1990, 1, 1),
            Gender = "Other",
            PhoneNumber = "0900000001",
            Address = "LearnAble HQ",
            Email = "admin@learnable.edu.vn",
            UserName = "admin",
            HashPassword = SeedPasswordHash,
            Role = UserRole.Admin,
            Status = UserStatus.Active,
            CreatedAt = SeedCreatedAt
        },

        // 3 Lecturer
        new User
        {
            UserId = Guid.Parse("22222222-0000-0000-0000-000000000001"),
            FullName = "Lecturer One",
            Dob = new DateOnly(1985, 3, 12),
            Gender = "Male",
            PhoneNumber = "0900000011",
            Address = "Ho Chi Minh City",
            Email = "lecturer1@learnable.edu.vn",
            UserName = "lecturer1",
            HashPassword = SeedPasswordHash,
            Role = UserRole.Lecturer,
            Status = UserStatus.Active,
            CreatedAt = SeedCreatedAt
        },
        new User
        {
            UserId = Guid.Parse("22222222-0000-0000-0000-000000000002"),
            FullName = "Lecturer Two",
            Dob = new DateOnly(1988, 7, 20),
            Gender = "Female",
            PhoneNumber = "0900000012",
            Address = "Ha Noi",
            Email = "lecturer2@learnable.edu.vn",
            UserName = "lecturer2",
            HashPassword = SeedPasswordHash,
            Role = UserRole.Lecturer,
            Status = UserStatus.Active,
            CreatedAt = SeedCreatedAt
        },
        new User
        {
            UserId = Guid.Parse("22222222-0000-0000-0000-000000000003"),
            FullName = "Lecturer Three",
            Dob = new DateOnly(1982, 11, 5),
            Gender = "Male",
            PhoneNumber = "0900000013",
            Address = "Da Nang",
            Email = "lecturer3@learnable.edu.vn",
            UserName = "lecturer3",
            HashPassword = SeedPasswordHash,
            Role = UserRole.Lecturer,
            Status = UserStatus.Active,
            CreatedAt = SeedCreatedAt
        },

        // 10 Student
        new User { UserId = Guid.Parse("33333333-0000-0000-0000-000000000001"), FullName = "Dinh Van Noi", Dob = new DateOnly(2003, 2, 1), Gender = "Male", PhoneNumber = "0900000101", Address = "Binh Duong", Email = "student1@learnable.edu.vn",UserCode ="SE1234",UserName = "student1", HashPassword = SeedPasswordHash, Role = UserRole.Student, Status = UserStatus.Active, CreatedAt = SeedCreatedAt },
        new User { UserId = Guid.Parse("33333333-0000-0000-0000-000000000002"), FullName = "Tran Quoc Toan", Dob = new DateOnly(2003, 4, 3), Gender = "Female", PhoneNumber = "0900000102", Address = "Binh Duong", Email = "student2@learnable.edu.vn",UserCode ="SE1224",UserName = "student2", HashPassword = SeedPasswordHash, Role = UserRole.Student, Status = UserStatus.Active, CreatedAt = SeedCreatedAt },
        new User { UserId = Guid.Parse("33333333-0000-0000-0000-000000000003"), FullName = "Pasan Nguyen", Dob = new DateOnly(2002, 6, 15), Gender = "Male", PhoneNumber = "0900000103", Address = "Ho Chi Minh City", Email = "student3@learnable.edu.vn",UserCode ="SE1237",UserName = "student3", HashPassword = SeedPasswordHash, Role = UserRole.Student, Status = UserStatus.Active, CreatedAt = SeedCreatedAt },
        new User { UserId = Guid.Parse("33333333-0000-0000-0000-000000000004"), FullName = "Ronal Do", Dob = new DateOnly(2003, 9, 22), Gender = "Female", PhoneNumber = "0900000104", Address = "Ho Chi Minh City", Email = "student4@learnable.edu.vn",UserCode ="SE1245",UserName = "student4", HashPassword = SeedPasswordHash, Role = UserRole.Student, Status = UserStatus.Active, CreatedAt = SeedCreatedAt },
        new User { UserId = Guid.Parse("33333333-0000-0000-0000-000000000005"), FullName = "Ankara Messi", Dob = new DateOnly(2004, 1, 30), Gender = "Male", PhoneNumber = "0900000105", Address = "Ha Noi", Email = "student5@learnable.edu.vn",UserCode ="SE1285",UserName = "student5", HashPassword = SeedPasswordHash, Role = UserRole.Student, Status = UserStatus.Active, CreatedAt = SeedCreatedAt },
        new User { UserId = Guid.Parse("33333333-0000-0000-0000-000000000006"), FullName = "Nguyen Van Muoi", Dob = new DateOnly(2002, 12, 8), Gender = "Female", PhoneNumber = "0900000106", Address = "Ha Noi", Email = "student6@learnable.edu.vn",UserCode = "SE1184", UserName = "student6", HashPassword = SeedPasswordHash, Role = UserRole.Student, Status = UserStatus.Active, CreatedAt = SeedCreatedAt },
        new User { UserId = Guid.Parse("33333333-0000-0000-0000-000000000007"), FullName = "Great Alexander", Dob = new DateOnly(2003, 5, 17), Gender = "Male", PhoneNumber = "0900000107", Address = "Da Nang", Email = "student7@learnable.edu.vn",UserCode ="SE1214",UserName = "student7", HashPassword = SeedPasswordHash, Role = UserRole.Student, Status = UserStatus.Active, CreatedAt = SeedCreatedAt },
        new User { UserId = Guid.Parse("33333333-0000-0000-0000-000000000008"), FullName = "Nguyen Phuong Hang", Dob = new DateOnly(2004, 3, 25), Gender = "Female", PhoneNumber = "0900000108", Address = "Can Tho", Email = "student8@learnable.edu.vn",UserCode = "SE1431", UserName = "student8", HashPassword = SeedPasswordHash, Role = UserRole.Student, Status = UserStatus.Active, CreatedAt = SeedCreatedAt },
        new User { UserId = Guid.Parse("33333333-0000-0000-0000-000000000009"), FullName = "Donal Trump", Dob = new DateOnly(2003, 8, 11), Gender = "Male", PhoneNumber = "0900000109", Address = "Can Tho", Email = "student9@learnable.edu.vn",UserCode = "SE1291", UserName = "student9", HashPassword = SeedPasswordHash, Role = UserRole.Student, Status = UserStatus.Active, CreatedAt = SeedCreatedAt },
        new User { UserId = Guid.Parse("33333333-0000-0000-0000-000000000010"), FullName = "Student Ten", Dob = new DateOnly(2002, 10, 2), Gender = "Female", PhoneNumber = "0900000110", Address = "Binh Duong", Email = "student10@learnable.edu.vn",UserCode = "SE1223", UserName = "student10", HashPassword = SeedPasswordHash, Role = UserRole.Student, Status = UserStatus.Active, CreatedAt = SeedCreatedAt },
    };
}
