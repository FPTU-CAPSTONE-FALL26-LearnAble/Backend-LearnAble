using Contract = LearnAble.BE.Services.Enums;
using Storage = LearnAble.BE.Repositories.Enums;

namespace LearnAble.BE.Services.Mappings;

public static class NotificationEnumMapping
{
    public static Contract.NotificationType ToContract(this Storage.NotificationType value) => value switch
    {
        Storage.NotificationType.GeneralAnnouncement => Contract.NotificationType.GeneralAnnouncement,
        Storage.NotificationType.SystemMaintenance => Contract.NotificationType.SystemMaintenance,
        Storage.NotificationType.ExamSchedulePublished => Contract.NotificationType.ExamSchedulePublished,
        Storage.NotificationType.PracticeSubmissionNeedsGrading => Contract.NotificationType.PracticeSubmissionNeedsGrading,
        Storage.NotificationType.ResultsReleased => Contract.NotificationType.ResultsReleased,
        _ => throw new ArgumentOutOfRangeException(nameof(value))
    };
    public static Storage.NotificationType ToStorage(this Contract.NotificationType value) => value switch
    {
        Contract.NotificationType.GeneralAnnouncement => Storage.NotificationType.GeneralAnnouncement,
        Contract.NotificationType.SystemMaintenance => Storage.NotificationType.SystemMaintenance,
        Contract.NotificationType.ExamSchedulePublished => Storage.NotificationType.ExamSchedulePublished,
        Contract.NotificationType.PracticeSubmissionNeedsGrading => Storage.NotificationType.PracticeSubmissionNeedsGrading,
        Contract.NotificationType.ResultsReleased => Storage.NotificationType.ResultsReleased,
        _ => throw new ArgumentOutOfRangeException(nameof(value))
    };
    public static Contract.NotificationStatus ToContract(this Storage.NotificationStatus value) => value switch
    {
        Storage.NotificationStatus.Draft => Contract.NotificationStatus.Draft,
        Storage.NotificationStatus.Published => Contract.NotificationStatus.Published,
        Storage.NotificationStatus.Archived => Contract.NotificationStatus.Archived,
        _ => throw new ArgumentOutOfRangeException(nameof(value))
    };
    public static Storage.NotificationStatus ToStorage(this Contract.NotificationStatus value) => value switch
    {
        Contract.NotificationStatus.Draft => Storage.NotificationStatus.Draft,
        Contract.NotificationStatus.Published => Storage.NotificationStatus.Published,
        Contract.NotificationStatus.Archived => Storage.NotificationStatus.Archived,
        _ => throw new ArgumentOutOfRangeException(nameof(value))
    };
}
