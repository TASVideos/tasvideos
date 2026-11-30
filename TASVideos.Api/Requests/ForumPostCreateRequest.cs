using TASVideos.Data.Entity.Forum;

namespace TASVideos.Api.Requests;

internal class ForumPostCreateRequest
{
	[SwaggerSchema("An optional subject for the post")]
	public string? Subject { get; init; }

	[SwaggerSchema("The post text, using the forum markup (BBCode)")]
	public string Text { get; init; } = "";

	[SwaggerSchema("The mood of the poster's avatar")]
	public ForumPostMood Mood { get; init; } = ForumPostMood.Normal;

	[SwaggerSchema("true to watch the topic, false to stop watching it. If not specified, the current watch status of the topic remains unchanged")]
	public bool? WatchTopic { get; init; }
}
