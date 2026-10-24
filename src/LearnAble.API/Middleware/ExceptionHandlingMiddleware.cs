using LearnAble.BE.API.Models.Common;
using LearnAble.BE.Repositories.Exceptions;
using LearnAble.BE.Repositories.Tenancy;
using LearnAble.BE.Services.Exceptions;

namespace LearnAble.BE.API.Middleware;
public sealed class ExceptionHandlingMiddleware
{
    private readonly RequestDelegate _next;
    public ExceptionHandlingMiddleware(RequestDelegate next)
    {
        _next = next;
    }

    public async Task InvokeAsync(HttpContext context)
    {
        try
        {
            await _next(context);
        }
        catch (LearnAble.BE.Repositories.Exceptions.RepositoryException exception)
        {
            var failure = exception.Failure;
            context.Response.StatusCode = failure switch
            {
                LearnAble.BE.Repositories.Exceptions.PersistenceFailure.CheckConstraint => StatusCodes.Status400BadRequest,
                LearnAble.BE.Repositories.Exceptions.PersistenceFailure.Storage => StatusCodes.Status503ServiceUnavailable,
                _ => StatusCodes.Status409Conflict
            };
            var message = failure switch
            {
                LearnAble.BE.Repositories.Exceptions.PersistenceFailure.UniqueConstraint => "A value already exists.",
                LearnAble.BE.Repositories.Exceptions.PersistenceFailure.ForeignKey => "A related resource no longer exists or is still in use.",
                LearnAble.BE.Repositories.Exceptions.PersistenceFailure.CheckConstraint => "Data violates a database constraint.",
                LearnAble.BE.Repositories.Exceptions.PersistenceFailure.Concurrency => "Resource changed. Reload and retry.",
                _ => "The database is unavailable. Retry later."
            };
            await context.Response.WriteAsJsonAsync(ApiResponse<object?>.Fail(message));
        }
        catch (Exception exception)when (exception is DuplicateCodeException or DuplicateEmailException or DuplicateUserCodeException or DuplicateProfileException or DuplicateDisplayOrderException)
        {
            context.Response.StatusCode = StatusCodes.Status409Conflict;
            await context.Response.WriteAsJsonAsync(ApiResponse<object?>.Fail(exception.Message));
        }
        catch (Exception exception)when (exception is TopicNotFoundException or QuestionNotFoundException)
        {
            context.Response.StatusCode = StatusCodes.Status404NotFound;
            await context.Response.WriteAsJsonAsync(ApiResponse<object?>.Fail(exception.Message));
        }
        catch (InvalidQuestionCreatorException exception)
        {
            context.Response.StatusCode = StatusCodes.Status401Unauthorized;
            await context.Response.WriteAsJsonAsync(ApiResponse<object?>.Fail(exception.Message));
        }
        catch (ExamRoomOperationException exception)
        {
            context.Response.StatusCode = exception.Error switch
            {
                ExamRoomOperationError.NotFound => StatusCodes.Status404NotFound,
                ExamRoomOperationError.Forbidden => StatusCodes.Status403Forbidden,
                ExamRoomOperationError.Conflict => StatusCodes.Status409Conflict,
                ExamRoomOperationError.AttemptStatusUnavailable => StatusCodes.Status503ServiceUnavailable,
                _ => StatusCodes.Status400BadRequest
            };
            await context.Response.WriteAsJsonAsync(ApiResponse<object?>.Fail(exception.Message));
        }
        catch (ExamSchedulingException exception)
        {
            context.Response.StatusCode = exception.Error switch
            {
                ExamSchedulingError.NotFound => StatusCodes.Status404NotFound,
                ExamSchedulingError.Conflict => StatusCodes.Status409Conflict,
                _ => StatusCodes.Status400BadRequest
            };
            await context.Response.WriteAsJsonAsync(ApiResponse<object?>.Fail(exception.Message));
        }
        catch (ExamAuthoringException exception)
        {
            context.Response.StatusCode = exception.Error switch
            {
                ExamError.NotFound => StatusCodes.Status404NotFound,
                ExamError.Conflict => StatusCodes.Status409Conflict,
                ExamError.PreconditionRequired => StatusCodes.Status428PreconditionRequired,
                ExamError.PreconditionFailed => StatusCodes.Status412PreconditionFailed,
                _ => StatusCodes.Status400BadRequest
            };
            await context.Response.WriteAsJsonAsync(ApiResponse<object?>.Fail(exception.Message));
        }
        catch (ExamPersistenceException exception)
        {
            context.Response.StatusCode = exception.IsConcurrency ? StatusCodes.Status412PreconditionFailed : StatusCodes.Status409Conflict;
            await context.Response.WriteAsJsonAsync(ApiResponse<object?>.Fail(exception.Message));
        }
        catch (DocumentParserUnavailableException exception)
        {
            context.Response.StatusCode = StatusCodes.Status503ServiceUnavailable;
            await context.Response.WriteAsJsonAsync(ApiResponse<object?>.Fail(exception.Message));
        }
        catch (FileStorageException exception)
        {
            context.Response.StatusCode = StatusCodes.Status503ServiceUnavailable;
            await context.Response.WriteAsJsonAsync(ApiResponse<object?>.Fail(exception.Message));
        }
        catch (MaterialConflictException exception)
        {
            context.Response.StatusCode = StatusCodes.Status409Conflict;
            await context.Response.WriteAsJsonAsync(ApiResponse<object?>.Fail(exception.Message));
        }
        catch (AudioConflictException exception)
        {
            context.Response.StatusCode = StatusCodes.Status409Conflict;
            await context.Response.WriteAsJsonAsync(ApiResponse<object?>.Fail(exception.Message));
        }
        catch (Exception exception)when (exception is UniversityAccessException or EntityNotFoundException or InvalidRequestException)
        {
            context.Response.StatusCode = exception is EntityNotFoundException ? StatusCodes.Status404NotFound : StatusCodes.Status400BadRequest;
            await context.Response.WriteAsJsonAsync(ApiResponse<object?>.Fail(exception is EntityNotFoundException ? "Related resource not found in the university." : exception.Message));
        }
    }
}
