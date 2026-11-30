using Microsoft.AspNetCore.Mvc;
using NutritionTrackingApp.Domain.Common;

namespace NutritionTrackingApp.Api.Common;

public static class ResultExtensions
{
    public static ActionResult ToActionResult(this Result result)
    {
        if (result.IsSuccess)
            return new NoContentResult();

        return MapError(result.Error);
    }

    public static ActionResult<T> ToActionResult<T>(this Result<T> result)
    {
        if (result.IsSuccess)
            return new OkObjectResult(result.Value);

        return MapError(result.Error);
    }

    public static ActionResult<T> ToCreatedAtActionResult<T>(
        this Result<T> result,
        string actionName,
        Func<T, object> routeValuesFactory)
    {
        if (result.IsSuccess)
        {
            var routeValues = routeValuesFactory(result.Value);
            return new CreatedAtActionResult(actionName, null, routeValues, result.Value);
        }

        return MapError(result.Error);
    }

    public static ActionResult<T> ToCreatedResult<T>(this Result<T> result)
    {
        if (result.IsSuccess)
            return new ObjectResult(result.Value) { StatusCode = StatusCodes.Status201Created };

        return MapError(result.Error);
    }

    private static ObjectResult MapError(Error error)
    {
        var errorResponse = new
        {
            code = error.Code,
            message = error.Message
        };

        return error.Type switch
        {
            ErrorType.NotFound => new NotFoundObjectResult(errorResponse),
            ErrorType.Validation => new BadRequestObjectResult(errorResponse),
            ErrorType.Conflict => new ConflictObjectResult(errorResponse),
            ErrorType.Unauthorized => new UnauthorizedObjectResult(errorResponse),
            ErrorType.Forbidden => new ObjectResult(errorResponse)
            {
                StatusCode = StatusCodes.Status403Forbidden
            },
            ErrorType.ServiceUnavailable => new ObjectResult(errorResponse)
            {
                StatusCode = StatusCodes.Status503ServiceUnavailable
            },
            _ => new ObjectResult(errorResponse)
            {
                StatusCode = StatusCodes.Status500InternalServerError
            }
        };
    }
}

