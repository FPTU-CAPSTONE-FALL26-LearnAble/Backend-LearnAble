namespace LearnAble.BE.Repositories.Storage;

public sealed class ProctoringStorageSettings
{
    public string BucketName { get; set; } = "learnanble";
    public string Prefix { get; set; } = "proctoring";
    public string Region { get; set; } = "ap-southeast-2";
    public string LocalRootPath { get; set; } = "storage-local";
}
