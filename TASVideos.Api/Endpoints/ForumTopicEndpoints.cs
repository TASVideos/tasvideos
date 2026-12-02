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

			group.MapPost("{id:int}/poll", async (int id, ForumPollRequest request, HttpContext context, IForumPostService forumPostService) =>
			{
				var authError = ApiResults.Authorize(PermissionTo.CreateForumPolls, context);
				if (authError is not null)
				{
					return authError;
				}

				var validationError = ApiResults.Validate(request, context);
				if (validationError is not null)
				{
					return validationError;
				}

				var result = await forumPostService.CreatePoll(context.User, id, request.ToPollCreate());

				return result.Status switch
				{
					ForumPollSaveStatus.TopicNotFound => ApiResults.NotFound(),
					ForumPollSaveStatus.AccessDenied => ApiResults.Forbid(),
					ForumPollSaveStatus.PollAlreadyExists => ApiResults.Conflict("The topic already has a poll"),
					ForumPollSaveStatus.Success => Results.Created($"/Forum/Topics/{id}", null),
					_ => ApiResults.BadRequest()
				};
			})
			.WithSummary("Adds a poll to the topic with the given id")
			.WithDescription("""
							<p>201 if the poll was created successfully</p>
							<p>400 if the request parameters are invalid</p>
							<p>403 if the user is not allowed to create polls</p>
							<p>404 if no topic was found</p>
							<p>409 if the topic already has a poll</p>
							""")
			.Produces(StatusCodes.Status201Created)
			.Produces(StatusCodes.Status400BadRequest)
			.Produces(StatusCodes.Status403Forbidden)
			.Produces(StatusCodes.Status404NotFound)
			.Produces(StatusCodes.Status409Conflict);

			group.MapPut("{id:int}/poll", async (int id, ForumPollRequest request, HttpContext context, IForumPostService forumPostService) =>
			{
				var authError = ApiResults.Authorize(PermissionTo.CreateForumPolls, context);
				if (authError is not null)
				{
					return authError;
				}

				var validationError = ApiResults.Validate(request, context);
				if (validationError is not null)
				{
					return validationError;
				}

				var result = await forumPostService.EditPoll(context.User, id, request.ToPollCreate());

				return result.Status switch
				{
					ForumPollSaveStatus.TopicNotFound => ApiResults.NotFound(),
					ForumPollSaveStatus.PollNotFound => ApiResults.NotFound(),
					ForumPollSaveStatus.AccessDenied => ApiResults.Forbid(),
					ForumPollSaveStatus.ConcurrencyFailure => ApiResults.Conflict("The poll may have already been deleted or updated"),
					ForumPollSaveStatus.Success => Results.Ok(),
					_ => ApiResults.BadRequest()
				};
			})
			.WithSummary("Updates the poll of the topic with the given id")
			.WithDescription("""
							<p>Replaces the configuration of the poll.
							If the poll has votes, only the close date is updated and the other fields are ignored.</p>
							<p>200 if the poll was updated successfully</p>
							<p>400 if the request parameters are invalid</p>
							<p>403 if the user is not allowed to edit polls</p>
							<p>404 if no topic was found, or the topic has no poll</p>
							<p>409 if an update conflict occurred</p>
							""")
			.Produces(StatusCodes.Status200OK)
			.Produces(StatusCodes.Status400BadRequest)
			.Produces(StatusCodes.Status403Forbidden)
			.Produces(StatusCodes.Status404NotFound)
			.Produces(StatusCodes.Status409Conflict);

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

			group.MapPost("{id:int}/topics", async (int id, ForumTopicCreateRequest request, HttpContext context, IForumPostService forumPostService) =>
			{
				var authError = ApiResults.Authorize(PermissionTo.CreateForumTopics, context);
				if (authError is not null)
				{
					return authError;
				}

				var validationError = ApiResults.Validate(request, context);
				if (validationError is not null)
				{
					return validationError;
				}

				var result = await forumPostService.CreateTopic(context.User, new NewForumTopic(
					id,
					request.Title,
					request.Text,
					request.Mood,
					request.Type,
					request.ContentType,
					request.Poll?.ToPollCreate(),
					request.WatchTopic,
					context.ActualIpAddress()?.ToString() ?? ""));

				return result.Status switch
				{
					ForumTopicCreateStatus.ForumNotFound => ApiResults.NotFound(),
					ForumTopicCreateStatus.AccessDenied => ApiResults.Forbid(),
					ForumTopicCreateStatus.Success => Results.Created($"/Forum/Topics/{result.TopicId}", new { Id = result.TopicId, result.PostId }),
					_ => ApiResults.BadRequest()
				};
			})
			.WithSummary("Creates a new topic in the subforum with the given id")
			.WithDescription("""
							<p>Creates the topic along with its first post, and optionally a poll.</p>
							<p>201 if the topic was created successfully, returns the id of the new topic and the id of its first post</p>
							<p>400 if the request parameters are invalid</p>
							<p>403 if the subforum does not allow new topics, or the user is not allowed to set the topic type or create polls</p>
							<p>404 if no subforum was found</p>
							""")
			.Produces(StatusCodes.Status201Created)
			.Produces(StatusCodes.Status400BadRequest)
			.Produces(StatusCodes.Status403Forbidden)
			.Produces(StatusCodes.Status404NotFound);

			return app;
		}
	}
}
