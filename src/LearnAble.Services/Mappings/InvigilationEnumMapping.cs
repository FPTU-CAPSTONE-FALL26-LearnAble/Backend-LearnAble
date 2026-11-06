using Contract = LearnAble.BE.Services.Enums;
using Storage = LearnAble.BE.Repositories.Enums;

namespace LearnAble.BE.Services.Mappings;

public static class InvigilationEnumMapping
{
    public static Contract.InvigilationPeriodStatus ToContract(this Storage.InvigilationPeriodStatus status) => status switch
    {
        Storage.InvigilationPeriodStatus.Draft => Contract.InvigilationPeriodStatus.Draft,
        Storage.InvigilationPeriodStatus.Open => Contract.InvigilationPeriodStatus.Open,
        Storage.InvigilationPeriodStatus.Closed => Contract.InvigilationPeriodStatus.Closed,
        Storage.InvigilationPeriodStatus.Cancelled => Contract.InvigilationPeriodStatus.Cancelled,
        _ => throw new ArgumentOutOfRangeException(nameof(status))
    };
    public static Storage.InvigilationPeriodStatus ToPersistence(this Contract.InvigilationPeriodStatus status) => status switch
    {
        Contract.InvigilationPeriodStatus.Draft => Storage.InvigilationPeriodStatus.Draft,
        Contract.InvigilationPeriodStatus.Open => Storage.InvigilationPeriodStatus.Open,
        Contract.InvigilationPeriodStatus.Closed => Storage.InvigilationPeriodStatus.Closed,
        Contract.InvigilationPeriodStatus.Cancelled => Storage.InvigilationPeriodStatus.Cancelled,
        _ => throw new ArgumentOutOfRangeException(nameof(status))
    };
}
