using TASVideos.Data.Entity.Forum;

namespace TASVideos.Api.Endpoints;

internal static class ForumTopicEndpoints
{
	extension(WebApplication app)
	{
		public WebApplication MapForumTopics()
		{
			var group = app.MapApiGroup("ForumTopics");

			group.MapGet("{id:int}", async (int id, HttpContext context, ApplicationDbContext db) =>
			{
				var canSeeRestricted = context.User.Has(PermissionTo.SeeRestrictedForums);
				var topics = await db.ForumTopics
					.ExcludeRestricted(canSeeRestricted)
					.ToForumTopicResponse()
					.SingleOrDefaultAsync(t => t.Id == id);

				return ApiResults.OkOr404(topics);
			});

			group.MapGet("{id:int}/posts", async (int id, [AsParameters] ApiRequest request, HttpContext context, ApplicationDbContext db) =>
			{
				var canSeeRestricted = context.User.Has(PermissionTo.SeeRestrictedForums);
				var posts = (await db.ForumPosts
					.ExcludeRestricted(canSeeRestricted)
					.ForTopic(id)
					.ToForumPostResponse()
					.SortAndPaginate(request)
					.ToListAsync())
					.FieldSelect(request);

				return Results.Ok(posts);
			});

			group.MapPost("{id:int}/posts", async (int id, ForumPostCreateRequest request, HttpContext context, IForumPostService forumPostService) =>
			{
				var authError = ApiResults.Authorize(PermissionTo.CreateForumPosts, context);
				if (authError is not null)
				{
					return authError;
				}

				var validationError = ApiResults.Validate(request, context);
				if (validationError is not null)
				{
					return validationError;
				}

				var result = await forumPostService.Create(context.User, new NewForumPost(id, request.Subject, request.Text, request.Mood, request.WatchTopic, context.ActualIpAddress()?.ToString() ?? ""));

				return result.Status switch
				{
					ForumPostCreateStatus.TopicNotFound => ApiResults.NotFound(),
					ForumPostCreateStatus.TopicLocked => ApiResults.Forbid(),
					ForumPostCreateStatus.Success => Results.Created($"/Forum/Posts/{result.PostId}", new { Id = result.PostId }),
					_ => ApiResults.BadRequest()
				};
			})
			.WithSummary("Creates a new post in the topic with the given id")
			.WithDescription("""
							<p>201 if the post was created successfully, returns the id of the new post</p>
							<p>400 if the request parameters are invalid</p>
							<p>403 if the topic is locked and the user cannot post in locked topics</p>
							<p>404 if no topic was found</p>
							""")
			.Produces(StatusCodes.Status201Created)
			.Produces(StatusCodes.Status400BadRequest)
			.Produces(StatusCodes.Status403Forbidden)
			.Produces(StatusCodes.Status404NotFound);

			group.MapGet("{id:int}/poll", async (int id, HttpContext context, ApplicationDbContext db) =>
			{
				var canSeeRestricted = context.User.Has(PermissionTo.SeeRestrictedForums);

				var topicExists = await db.ForumTopics
					.ExcludeRestricted(canSeeRestricted)
					.AnyAsync(f => f.Id == id);
				if (!topicExists)
				{
					return Results.NotFound();
				}

				var poll = await db.ForumPolls
					.Where(p => p.TopicId == id)
					.Select(p => new
					{
						p.Id,
						p.TopicId,
						p.Question,
						p.CloseDate,
						p.MultiSelect,
						p.CreateTimestamp,
						p.LastUpdateTimestamp
					})
					.SingleOrDefaultAsync();

				return ApiResults.OkOr404(poll);
			});

			return app;
		}

		public WebApplication MapSubforums()
		{
			var group = app.MapApiGroup("SubForums");

			group.MapGet("{id:int}", async (int id, HttpContext context, ApplicationDbContext db) =>
			{
				var canSeeRestricted = context.User.Has(PermissionTo.SeeRestrictedForums);
				var topics = await db.Forums
					.ExcludeRestricted(canSeeRestricted)
					.Select(f => new
					{
						f.Id,
						f.CategoryId,
						f.Name,
						f.ShortName,
						f.Description,
						f.Ordinal,
						f.Restricted,
						f.CanCreateTopics,
						f.CreateTimestamp,
						f.LastUpdateTimestamp
					})
					.SingleOrDefaultAsync(t => t.Id == id);

				return ApiResults.OkOr404(topics);
			});

			group.MapGet("{id:int}/topics", async (int id, [AsParameters] ApiRequest request, HttpContext context, ApplicationDbContext db) =>
			{
				var canSeeRestricted = context.User.Has(PermissionTo.SeeRestrictedForums);
				var topics = (await db.ForumTopics
					.ForForum(id)
					.ExcludeRestricted(canSeeRestricted)
					.ToForumTopicResponse()
					.SortAndPaginate(request)
					.ToListAsync())
					.FieldSelect(request);

				return Results.Ok(topics);
			});

			return app;
		}
	}
}
