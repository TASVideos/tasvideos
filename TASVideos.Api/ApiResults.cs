using Microsoft.Extensions.DependencyInjection;

namespace TASVideos.Api;

internal static class ApiResults
{
	public static IResult OkOr404(object? result)
		=> result is null
			? NotFound()
			: Results.Ok(result);

	public static IResult? Validate<T>(T request, HttpContext context)
	{
		var validator = context.RequestServices.GetRequiredService<IValidator<T>>();
		var validationResult = validator.Validate(request);
		return validationResult.IsValid
			? null
			: Results.ValidationProblem(validationResult.ToDictionary());
	}

	public static IResult? Authorize(PermissionTo permission, HttpContext context)
	{
		if (!context.User.IsLoggedIn())
		{
			return Unauthorized();
		}

		if (!context.User.Has(permission))
		{
			return Forbid();
		}

		return null;
	}

	public static IResult? AuthorizeAny(IEnumerable<PermissionTo> permissions, HttpContext context)
	{
		if (!context.User.IsLoggedIn())
		{
			return Unauthorized();
		}

		if (!context.User.HasAny(permissions))
		{
			return Forbid();
		}

		return null;
	}

	public static IResult BadRequest()
		=> Results.Json(new { Title = "Bad Request", Status = 400 }, statusCode: 400);

	public static IResult Unauthorized()
		=> Results.Json(new { Title = "Unauthorized", Status = 401 }, statusCode: 401);

	public static IResult Forbid()
		=> Results.Json(new { Title = "Forbidden", Status = 403 }, statusCode: 403);

	public static IResult NotFound()
		=> Results.Json(new { Title = "Not Found", Status = 404 }, statusCode: 404);

	public static IResult Conflict(string message)
		=> Results.Json(new { Title = "Conflict", Message = message, Status = 409 }, statusCode: 409);
}
