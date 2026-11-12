using LearnAble.BE.API.Models.Common;
using LearnAble.BE.API.Models.RequestModel;
using LearnAble.BE.API.Models.ResponseModel;
using LearnAble.BE.Services.DTOs;

namespace LearnAble.BE.API.Models.Mappings;

public static class UserShortcutModelMapper
{
    public static UserShortcutRequest ToServiceDto(this UserShortcutRequestModel model)
    {
        return new UserShortcutRequest(model.ActionCode, model.KeyCombination, model.IsEnabled!.Value);
    }

    public static UserShortcutResponseModel ToResponseModel(this UserShortcutDto dto)
    {
        return new UserShortcutResponseModel(
            dto.ShortcutId,
            dto.ActionCode,
            dto.KeyCombination,
            dto.IsEnabled,
            dto.CreatedAt,
            dto.UpdatedAt,
            UserShortcutETagHelper.Create(dto.ShortcutId, dto.Revision));
    }

    public static UserShortcutCatalogResponseModel ToResponseModel(this UserShortcutCatalogDto dto)
    {
        var actions = dto.Actions.Select(action => new ShortcutActionResponseModel(action.Code, action.Name, action.Description)).ToList();
        return new UserShortcutCatalogResponseModel(actions, dto.KeyCodes, dto.ModifierOrder,
            dto.ReservedCombinations, dto.RequiresControlAltOrMeta);
    }
}
