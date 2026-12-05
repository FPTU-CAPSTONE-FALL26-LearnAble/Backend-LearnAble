using LearnAble.BE.Repositories.Entities;
using LearnAble.BE.Repositories.Interfaces;
using LearnAble.BE.Services.DTOs;
using LearnAble.BE.Services.Exceptions;
using LearnAble.BE.Services.Interfaces;

namespace LearnAble.BE.Services.Implementations;
public sealed class ExamTypeService : IExamTypeService
{
    private readonly IExamTypeRepository _repository;
    private readonly IUniversityAccessContext _actor;
    public ExamTypeService(IExamTypeRepository repository, IUniversityAccessContext actor)
    {
        _repository = repository;
        _actor = actor;
    }

    private static ExamTypeDto MapToDto(ExamType entity)
    {
        return new(entity.ExamTypeId, entity.Code, entity.Name, entity.Description, entity.IsActive, entity.UniversityId);
    }

    private static void Require(bool valid, string message, ExamError error)
    {
        if (!valid)
        {
            throw new ExamAuthoringException(error, message);
        }
    }

    private static void ValidateText(string value, int max, string field)
    {
        if (string.IsNullOrWhiteSpace(value) || value.Length > max)
        {
            throw new ExamAuthoringException(ExamError.InvalidRequest, $"{field} is required, maximum {max} characters.");
        }
    }

    public async Task<IReadOnlyList<ExamTypeDto>> GetExamTypesAsync(bool includeInactive, CancellationToken cancellationToken)
    {
        return (await _repository.GetTypesAsync(includeInactive, cancellationToken)).Select(MapToDto).ToList();
    }

    public async Task<ExamTypeDto> GetExamTypeByIdAsync(Guid id, CancellationToken cancellationToken)
    {
        return MapToDto(await _repository.GetTypeAsync(id, cancellationToken) ?? throw new ExamAuthoringException(ExamError.NotFound, "Exam type not found."));
    }

    public async Task<ExamTypeDto> SaveExamTypeAsync(Guid? id, ExamTypeRequest request, CancellationToken cancellationToken)
    {
        if (_actor.Role != "Staff" || !_actor.UniversityId.HasValue || _actor.IsSystemAdministrator)
        { throw new AccessDeniedException("Only Staff can configure exam types in their university."); }
        ValidateText(request.Code, 40, "Code");
        ValidateText(request.Name, 250, "Name");
        var entity = id.HasValue ? await _repository.GetTypeAsync(id.Value, cancellationToken) ?? throw new ExamAuthoringException(ExamError.NotFound, "Exam type not found.") : new ExamType { UniversityId = _actor.UniversityId!.Value };
        Require(entity.UniversityId == _actor.UniversityId, "Exam type not found.", ExamError.NotFound);
        var code = request.Code.Trim().ToUpperInvariant();
        Require(!await _repository.TypeCodeExistsAsync(code, entity.ExamTypeId, cancellationToken), "Exam type code already exists.", ExamError.Conflict);
        entity.Code = code;
        entity.Name = request.Name.Trim();
        entity.Description = request.Description;
        entity.IsActive = request.IsActive;
        if (!id.HasValue)
        {
            await _repository.AddAsync(entity);
        }

        await _repository.SaveChangesAsync(cancellationToken);
        return MapToDto(entity);
    }

    public async Task DeleteExamTypeAsync(Guid id, CancellationToken cancellationToken)
    {
        if (_actor.Role != "Staff" || !_actor.UniversityId.HasValue || _actor.IsSystemAdministrator)
        { throw new AccessDeniedException("Only Staff can configure exam types in their university."); }
        var entity = await _repository.GetTypeAsync(id, cancellationToken) ?? throw new ExamAuthoringException(ExamError.NotFound, "Exam type not found.");
        Require(entity.UniversityId == _actor.UniversityId, "Exam type not found.", ExamError.NotFound);
        Require(!await _repository.TypeIsUsedAsync(id, cancellationToken), "Exam type is in use. Deactivate it instead.", ExamError.Conflict);
        _repository.Remove(entity);
        await _repository.SaveChangesAsync(cancellationToken);
    }
}
