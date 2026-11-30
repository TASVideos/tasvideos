using TASVideos.Data.Entity.Forum;

namespace TASVideos.Api.Endpoints;

internal static class ForumPostEndpoints
{
	private static readonly PermissionTo[] EditPermissions =
	[
		PermissionTo.SeeRestrictedForums,
		PermissionTo.CreateForumPosts,
		PermissionTo.EditForumPosts,
		PermissionTo.DeleteForumPosts,
		PermissionTo.EditUsersForumPosts
	];

	public static WebApplication MapForumPosts(this WebApplication app)
	{
		var group = app.MapApiGroup("ForumPosts");

		group.MapGet("{id:int}", async (int id, HttpContext context, ApplicationDbContext db) =>
		{
			var canSeeRestricted = context.User.Has(PermissionTo.SeeRestrictedForums);
			var post = await db.ForumPosts
				.ExcludeRestricted(canSeeRestricted)
				.ToForumPostResponse()
				.SingleOrDefaultAsync(p => p.Id == id);

			return ApiResults.OkOr404(post);
		})
		.ProducesFromId<ForumPostResponse>("forum post");

		group.MapPut("{id:int}", async (int id, ForumPostEditRequest request, HttpContext context, IForumPostService forumPostService) =>
		{
			var authError = ApiResults.AuthorizeAny(EditPermissions, context);
			if (authError is not null)
			{
				return authError;
			}

			var validationError = ApiResults.Validate(request, context);
			if (validationError is not null)
			{
				return validationError;
			}

			var result = await forumPostService.Edit(context.User, new ForumPostEdit(id, request.TopicTitle, request.Subject, request.Text, request.Mood, MinorEdit: false));

			return result switch
			{
				ForumPostEditResult.NotFound => ApiResults.NotFound(),
				ForumPostEditResult.AccessDenied => ApiResults.Forbid(),
				ForumPostEditResult.ConcurrencyFailure => ApiResults.Conflict("The post may have already been deleted or updated"),
				ForumPostEditResult.Success => Results.Ok(),
				_ => ApiResults.BadRequest()
			};
		})
		.WithSummary("Updates an existing post")
		.WithDescription("""
						<p>Replaces the subject, text, and mood of the post.</p>
						<p>200 if the post was updated successfully</p>
						<p>400 if the request parameters are invalid</p>
						<p>403 if the user is not allowed to edit the post</p>
						<p>404 if no post was found</p>
						<p>409 if the post was changed or deleted at the same time</p>
						""")
		.Produces(StatusCodes.Status200OK)
		.Produces(StatusCodes.Status400BadRequest)
		.Produces(StatusCodes.Status403Forbidden)
		.Produces(StatusCodes.Status404NotFound)
		.Produces(StatusCodes.Status409Conflict);

		group.MapDelete("{id:int}", async (int id, HttpContext context, IForumPostService forumPostService) =>
		{
			var authError = ApiResults.AuthorizeAny(EditPermissions, context);
			if (authError is not null)
			{
				return authError;
			}

			var result = await forumPostService.Delete(context.User, id);
			return result.Status switch
			{
				ForumPostDeleteStatus.NotFound => ApiResults.NotFound(),
				ForumPostDeleteStatus.AccessDenied => ApiResults.Forbid(),
				ForumPostDeleteStatus.NotLastPost => ApiResults.Forbid(),
				ForumPostDeleteStatus.Success => Results.Ok(),
				_ => ApiResults.BadRequest()
			};
		})
		.WithSummary("Deletes an existing post")
		.WithDescription("""
						<p>Without permission to delete posts, users can only delete their own post if it is the last post of the topic.
						Deletes the topic as well if the post is the only post of the topic.</p>
						<p>200 if the post was deleted successfully</p>
						<p>403 if the user is not allowed to delete the post</p>
						<p>404 if no post was found</p>
						""")
		.Produces(StatusCodes.Status200OK)
		.Produces(StatusCodes.Status403Forbidden)
		.Produces(StatusCodes.Status404NotFound);

		return app;
	}
}
