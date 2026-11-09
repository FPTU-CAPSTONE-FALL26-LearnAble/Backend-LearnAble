using LearnAble.BE.Services.DTOs;

namespace LearnAble.BE.Services.Interfaces;

public interface IGestureConfigurationService
{
    Task<GestureConfigurationDto> GetCurrentAsync(CancellationToken cancellationToken);
    Task<GestureConfigurationDto> GetVersionAsync(long version, CancellationToken cancellationToken);
    Task<GestureCatalogDto> GetCatalogAsync(CancellationToken cancellationToken);
    Task<GestureEditStatusDto> GetEditStatusAsync(CancellationToken cancellationToken);
    Task<PagedResult<GestureVersionDto>> GetHistoryAsync(int page, int pageSize, CancellationToken cancellationToken);
    Task<GestureConfigurationDto> UpdateAsync(GestureConfigurationRequest request, GestureRevisionDto expected, CancellationToken cancellationToken);
}
