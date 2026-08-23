using LearnAble.BE.Repositories.Entities;
using LearnAble.BE.Repositories.Enums;

namespace LearnAble.BE.Repositories.Seed;

public static class UserSeedData
{

    private const string SeedPasswordHash = "$2a$11$8K1p/a0dURXAm7QiTRqFO.3W6qDVptOnhRAgFdmVvj9uOfk1FfMU2";

    private static readonly DateTime SeedCreatedAt = new(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc);

    public static List<User> GetSeedUsers() => new()
    {
        new User
        {
            UserId = Guid.Parse("11111111-0000-0000-0000-000000000001"),
            UserName = "Admin System",
            Dob = new DateOnly(1990, 1, 1),
            Gender = "Other",
            PhoneNumber = "0900000001",
            Address = "LearnAble HQ",
            Email = "admin@learnable.edu.vn",
            HashPassword = SeedPasswordHash,
            Role = UserRole.Admin,
            Status = UserStatus.Active,
            CreatedAt = SeedCreatedAt
        },

        // 3 Lecturer
        new User
        {
            UserId = Guid.Parse("22222222-0000-0000-0000-000000000001"),
            UserName = "Lecturer One",
            Dob = new DateOnly(1985, 3, 12),
            Gender = "Male",
            PhoneNumber = "0900000011",
            Address = "Ho Chi Minh City",
            Email = "lecturer1@learnable.edu.vn",
            HashPassword = SeedPasswordHash,
            Role = UserRole.Lecturer,
            Status = UserStatus.Active,
            CreatedAt = SeedCreatedAt
        },
        new User
        {
            UserId = Guid.Parse("22222222-0000-0000-0000-000000000002"),
            UserName = "Lecturer Two",
            Dob = new DateOnly(1988, 7, 20),
            Gender = "Female",
            PhoneNumber = "0900000012",
            Address = "Ha Noi",
            Email = "lecturer2@learnable.edu.vn",
            HashPassword = SeedPasswordHash,
            Role = UserRole.Lecturer,
            Status = UserStatus.Active,
            CreatedAt = SeedCreatedAt
        },
        new User
        {
            UserId = Guid.Parse("22222222-0000-0000-0000-000000000003"),
            UserName = "Lecturer Three",
            Dob = new DateOnly(1982, 11, 5),
            Gender = "Male",
            PhoneNumber = "0900000013",
            Address = "Da Nang",
            Email = "lecturer3@learnable.edu.vn",
            HashPassword = SeedPasswordHash,
            Role = UserRole.Lecturer,
            Status = UserStatus.Active,
            CreatedAt = SeedCreatedAt
        },

        // 10 Student
        new User { UserId = Guid.Parse("33333333-0000-0000-0000-000000000001"), UserName = "Dinh Van Noi", Dob = new DateOnly(2003, 2, 1), Gender = "Male", PhoneNumber = "0900000101", Address = "Binh Duong", Email = "student1@learnable.edu.vn", HashPassword = SeedPasswordHash, Role = UserRole.Student, Status = UserStatus.Active, CreatedAt = SeedCreatedAt },
        new User { UserId = Guid.Parse("33333333-0000-0000-0000-000000000002"), UserName = "Tran Quoc Toan", Dob = new DateOnly(2003, 4, 3), Gender = "Female", PhoneNumber = "0900000102", Address = "Binh Duong", Email = "student2@learnable.edu.vn", HashPassword = SeedPasswordHash, Role = UserRole.Student, Status = UserStatus.Active, CreatedAt = SeedCreatedAt },
        new User { UserId = Guid.Parse("33333333-0000-0000-0000-000000000003"), UserName = "Pasan Nguyen", Dob = new DateOnly(2002, 6, 15), Gender = "Male", PhoneNumber = "0900000103", Address = "Ho Chi Minh City", Email = "student3@learnable.edu.vn", HashPassword = SeedPasswordHash, Role = UserRole.Student, Status = UserStatus.Active, CreatedAt = SeedCreatedAt },
        new User { UserId = Guid.Parse("33333333-0000-0000-0000-000000000004"), UserName = "Ronal Do", Dob = new DateOnly(2003, 9, 22), Gender = "Female", PhoneNumber = "0900000104", Address = "Ho Chi Minh City", Email = "student4@learnable.edu.vn", HashPassword = SeedPasswordHash, Role = UserRole.Student, Status = UserStatus.Active, CreatedAt = SeedCreatedAt },
        new User { UserId = Guid.Parse("33333333-0000-0000-0000-000000000005"), UserName = "Ankara Messi", Dob = new DateOnly(2004, 1, 30), Gender = "Male", PhoneNumber = "0900000105", Address = "Ha Noi", Email = "student5@learnable.edu.vn", HashPassword = SeedPasswordHash, Role = UserRole.Student, Status = UserStatus.Active, CreatedAt = SeedCreatedAt },
        new User { UserId = Guid.Parse("33333333-0000-0000-0000-000000000006"), UserName = "Nguyen Van Muoi", Dob = new DateOnly(2002, 12, 8), Gender = "Female", PhoneNumber = "0900000106", Address = "Ha Noi", Email = "student6@learnable.edu.vn", HashPassword = SeedPasswordHash, Role = UserRole.Student, Status = UserStatus.Active, CreatedAt = SeedCreatedAt },
        new User { UserId = Guid.Parse("33333333-0000-0000-0000-000000000007"), UserName = "Great Alexander", Dob = new DateOnly(2003, 5, 17), Gender = "Male", PhoneNumber = "0900000107", Address = "Da Nang", Email = "student7@learnable.edu.vn", HashPassword = SeedPasswordHash, Role = UserRole.Student, Status = UserStatus.Active, CreatedAt = SeedCreatedAt },
        new User { UserId = Guid.Parse("33333333-0000-0000-0000-000000000008"), UserName = "Nguyen Phuong Hang", Dob = new DateOnly(2004, 3, 25), Gender = "Female", PhoneNumber = "0900000108", Address = "Can Tho", Email = "student8@learnable.edu.vn", HashPassword = SeedPasswordHash, Role = UserRole.Student, Status = UserStatus.Active, CreatedAt = SeedCreatedAt },
        new User { UserId = Guid.Parse("33333333-0000-0000-0000-000000000009"), UserName = "Donal Trump", Dob = new DateOnly(2003, 8, 11), Gender = "Male", PhoneNumber = "0900000109", Address = "Can Tho", Email = "student9@learnable.edu.vn", HashPassword = SeedPasswordHash, Role = UserRole.Student, Status = UserStatus.Active, CreatedAt = SeedCreatedAt },
        new User { UserId = Guid.Parse("33333333-0000-0000-0000-000000000010"), UserName = "Student Ten", Dob = new DateOnly(2002, 10, 2), Gender = "Female", PhoneNumber = "0900000110", Address = "Binh Duong", Email = "student10@learnable.edu.vn", HashPassword = SeedPasswordHash, Role = UserRole.Student, Status = UserStatus.Active, CreatedAt = SeedCreatedAt },
    };
}
