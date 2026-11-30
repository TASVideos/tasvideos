using System.Security.Claims;
using TASVideos.Core.Services.ExternalMediaPublisher;

namespace TASVideos.Core.Services;

public interface IForumPostService
{
	bool CanEditPost(ClaimsPrincipal user, int posterId);
	Task<ForumPostCreateResult> Create(ClaimsPrincipal user, NewForumPost post);
	Task<ForumPostEditResult> Edit(ClaimsPrincipal user, ForumPostEdit edit);
	Task<ForumPostDeleteResult> Delete(ClaimsPrincipal user, int postId);
}

internal class ForumPostService(
	ApplicationDbContext db,
	IExternalMediaPublisher publisher,
	IForumService forumService,
	IUserManager userManager,
	ITopicWatcher topicWatcher)
	: IForumPostService
{
	public bool CanEditPost(ClaimsPrincipal user, int posterId) => user.Has(PermissionTo.EditUsersForumPosts)
		|| (user.Has(PermissionTo.EditForumPosts) && posterId == user.GetUserId());

	public async Task<ForumPostCreateResult> Create(ClaimsPrincipal user, NewForumPost post)
	{
		var topic = await db.ForumTopics
			.Include(t => t.Forum)
			.SingleOrDefaultAsync(t => t.Id == post.TopicId);

		if (topic is null || (topic.Forum!.Restricted && !user.Has(PermissionTo.SeeRestrictedForums)))
		{
			return new(ForumPostCreateStatus.TopicNotFound);
		}

		if (topic.IsLocked && !user.Has(PermissionTo.PostInLockedTopics))
		{
			return new(ForumPostCreateStatus.TopicLocked);
		}

		var poster = await userManager.GetRequiredUser(user);
		var id = await forumService.CreatePost(new PostCreate(topic.ForumId, topic.Id, post.Subject, post.Text, poster.Id, poster.UserName, post.Mood, post.IpAddress, post.WatchTopic));

		var mood = post.Mood != ForumPostMood.Normal ? $" (Mood: {post.Mood})" : "";
		var subject = string.IsNullOrWhiteSpace(post.Subject) ? "" : $" ({post.Subject})";
		if (!topic.Forum.Restricted && topic.ContentType != ForumTopicContentType.Regular)
		{
			await publisher.AnnounceNewsPost(
				$"[News Post]({{0}}) by {poster.UserName}{mood}",
				$"{topic.Forum.ShortName}: {topic.Title}{subject}",
				id);
		}
		else
		{
			await publisher.SendForum(
				topic.Forum.Restricted,
				$"[New Post]({{0}}) by {poster.UserName}{mood}",
				$"{topic.Forum.ShortName}: {topic.Title}{subject}",
				$"Forum/Posts/{id}");
		}

		await userManager.AssignAutoAssignableRolesByPost(poster.Id);
		await topicWatcher.NotifyNewPost(id, topic.Id, topic.Title, poster.Id);

		return new(ForumPostCreateStatus.Success, id);
	}

	public async Task<ForumPostEditResult> Edit(ClaimsPrincipal user, ForumPostEdit edit)
	{
		var forumPost = await db.ForumPosts
			.Include(p => p.Topic)
			.Include(p => p.Topic!.Forum)
			.ExcludeRestricted(user.Has(PermissionTo.SeeRestrictedForums))
			.SingleOrDefaultAsync(p => p.Id == edit.PostId);

		if (forumPost is null)
		{
			return ForumPostEditResult.NotFound;
		}

		if (!CanEditPost(user, forumPost.PosterId))
		{
			return ForumPostEditResult.AccessDenied;
		}

		if (!string.IsNullOrWhiteSpace(edit.TopicTitle))
		{
			var firstPostId = await db.ForumPosts
				.ForTopic(forumPost.Topic!.Id)
				.OldestToNewest()
				.Select(p => p.Id)
				.FirstAsync();
			if (edit.PostId == firstPostId)
			{
				forumPost.Topic!.Title = edit.TopicTitle;
			}
		}

		forumPost.Subject = edit.Subject;
		forumPost.Text = edit.Text;
		forumPost.PosterMood = edit.Mood;
		forumPost.PostEditedTimestamp = DateTime.UtcNow;

		var result = await db.TrySaveChanges();
		if (result.IsSuccess())
		{
			forumService.CacheEditedPostActivity(forumPost.ForumId, forumPost.Topic!.Id, forumPost.Id, (DateTime)forumPost.PostEditedTimestamp);
			if (!edit.MinorEdit)
			{
				await publisher.SendForum(
					forumPost.Topic!.Forum!.Restricted,
					$"[Post]({{0}}) edited by {user.Name()}",
					$"{forumPost.Topic.Forum.ShortName}: {forumPost.Topic.Title}",
					$"Forum/Posts/{edit.PostId}");
			}
		}

		return result switch
		{
			SaveResult.Success => ForumPostEditResult.Success,
			SaveResult.ConcurrencyFailure => ForumPostEditResult.ConcurrencyFailure,
			_ => ForumPostEditResult.UpdateFailure
		};
	}

	public async Task<ForumPostDeleteResult> Delete(ClaimsPrincipal user, int postId)
	{
		var post = await db.ForumPosts
			.ExcludeRestricted(user.Has(PermissionTo.SeeRestrictedForums))
			.Select(p => new
			{
				p.Id,
				p.TopicId,
				p.Topic!.Forum!.Restricted,
				p.Topic!.ForumId,
				ForumShortName = p.Topic!.Forum!.ShortName,
				TopicTitle = p.Topic!.Title,
				p.PosterId
			})
			.SingleOrDefaultAsync(p => p.Id == postId);

		if (post is null)
		{
			return new(ForumPostDeleteStatus.NotFound);
		}

		if (!user.Has(PermissionTo.DeleteForumPosts))
		{
			if (user.GetUserId() != post.PosterId)
			{
				return new(ForumPostDeleteStatus.AccessDenied);
			}

			var lastPostId = await db.ForumPosts
				.ForTopic(post.TopicId ?? -1)
				.ByMostRecent()
				.Select(p => p.Id)
				.FirstAsync();

			if (lastPostId != post.Id)
			{
				return new(ForumPostDeleteStatus.NotLastPost);
			}
		}

		var postCount = await db.ForumPosts.CountAsync(t => t.TopicId == post.TopicId);

		await db.ForumPosts.Where(p => p.Id == postId).ExecuteDeleteAsync();

		var topicDeleted = false;
		if (postCount == 1)
		{
			await db.ForumTopics.Where(t => t.Id == post.TopicId).ExecuteDeleteAsync();
			topicDeleted = true;
		}

		forumService.ClearLatestPostCache();
		forumService.ClearTopicActivityCache();
		await publisher.SendForum(
			post.Restricted,
			$"[{(topicDeleted ? "Topic" : "Post")} DELETED]({{0}}) by {user.Name()}",
			$"{post.ForumShortName}: {post.TopicTitle}",
			topicDeleted ? "" : $"Forum/Topics/{post.TopicId}");

		return new(ForumPostDeleteStatus.Success, post.ForumId, post.TopicId ?? 0, topicDeleted);
	}
}

public record NewForumPost(
	int TopicId,
	string? Subject,
	string Text,
	ForumPostMood Mood,
	bool? WatchTopic,
	string IpAddress);

public record ForumPostEdit(
	int PostId,
	string? TopicTitle,
	string? Subject,
	string Text,
	ForumPostMood Mood,
	bool MinorEdit);

public enum ForumPostCreateStatus { Success, TopicNotFound, TopicLocked }
public record ForumPostCreateResult(ForumPostCreateStatus Status, int PostId = 0);

public enum ForumPostEditResult { Success, NotFound, AccessDenied, ConcurrencyFailure, UpdateFailure }

public enum ForumPostDeleteStatus { Success, NotFound, AccessDenied, NotLastPost }
public record ForumPostDeleteResult(ForumPostDeleteStatus Status, int ForumId = 0, int TopicId = 0, bool TopicDeleted = false);
