using TASVideos.Data.Entity.Forum;

namespace TASVideos.Api.Requests;

internal class ForumTopicCreateRequest
{
	[SwaggerSchema("The title of the new topic")]
	public string Title { get; init; } = "";

	[SwaggerSchema("The text of the first post, using the forum markup (BBCode)")]
	public string Text { get; init; } = "";

	[SwaggerSchema("The mood of the poster's avatar")]
	public ForumPostMood Mood { get; init; } = ForumPostMood.Normal;

	[SwaggerSchema("The topic type. Requires permission to set the topic type unless Regular")]
	public ForumTopicType Type { get; init; } = ForumTopicType.Regular;

	[SwaggerSchema("The content type of the topic. Requires permission to set the topic type unless Regular")]
	public ForumTopicContentType ContentType { get; init; } = ForumTopicContentType.Regular;

	[SwaggerSchema("An optional poll to attach to the topic. Requires permission to create polls")]
	public ForumPollRequest? Poll { get; init; }

	[SwaggerSchema("true to watch the topic, false or unspecified to not watch it")]
	public bool? WatchTopic { get; init; }
}
