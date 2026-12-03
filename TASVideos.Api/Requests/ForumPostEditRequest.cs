using TASVideos.Data.Entity.Forum;

namespace TASVideos.Api.Requests;

internal class ForumPostEditRequest
{
	[SwaggerSchema("A new title for the topic if the post is the first post of the topic")]
	public string? TopicTitle { get; init; }

	[SwaggerSchema("An optional subject for the post")]
	public string? Subject { get; init; }

	[SwaggerSchema("The post text, using the forum markup (BBCode)")]
	public string Text { get; init; } = "";

	[SwaggerSchema("The mood of the poster's avatar")]
	public ForumPostMood Mood { get; init; } = ForumPostMood.Normal;
}
