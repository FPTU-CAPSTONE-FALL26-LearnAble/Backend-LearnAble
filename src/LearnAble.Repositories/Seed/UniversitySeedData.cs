using LearnAble.BE.Repositories.Entities;
using LearnAble.BE.Repositories.Enums;

namespace LearnAble.BE.Repositories.Seed;

public static class UniversitySeedData
{
    private static readonly DateTimeOffset SeedCreatedAt = new(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);

    public static List<University> GetSeedUniversities() => new()
    {
        new() { UniversityId = SeedIds.Universities[0], Code = "FPTU", Name = "FPT University", ShortName = "FPTU", NameEn = "FPT University", Address = "Hoa Lac Hi-Tech Park, Hanoi, Vietnam", Phone = "024 7300 1866", ContactEmail = "contact@fpt.edu.vn", Subdomain = "fpt", EmailDomain = "fpt.edu.vn", LogoUrl = "https://daihoc.fpt.edu.vn/logo.png", Status = UniversityStatus.Active, CreatedAt = SeedCreatedAt, UpdatedAt = SeedCreatedAt },
        new() { UniversityId = SeedIds.Universities[1], Code = "VNU", Name = "Vietnam National University, Hanoi", ShortName = "VNU", NameEn = "Vietnam National University, Hanoi", Address = "Xuan Thuy, Cau Giay, Hanoi, Vietnam", Phone = "024 3754 7670", ContactEmail = "contact@vnu.edu.vn", Subdomain = "vnu", EmailDomain = "vnu.edu.vn", Status = UniversityStatus.Active, CreatedAt = SeedCreatedAt, UpdatedAt = SeedCreatedAt },
        new() { UniversityId = SeedIds.Universities[2], Code = "HCMUT", Name = "Ho Chi Minh City University of Technology", ShortName = "HCMUT", NameEn = "Ho Chi Minh City University of Technology", Address = "268 Ly Thuong Kiet, Ho Chi Minh City, Vietnam", Phone = "028 3864 7256", ContactEmail = "contact@hcmut.edu.vn", Subdomain = "hcmut", EmailDomain = "hcmut.edu.vn", Status = UniversityStatus.Active, CreatedAt = SeedCreatedAt, UpdatedAt = SeedCreatedAt }
    };
}
