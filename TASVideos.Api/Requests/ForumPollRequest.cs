namespace TASVideos.Api.Requests;

internal class ForumPollRequest
{
	[SwaggerSchema("The poll question")]
	public string Question { get; init; } = "";

	[SwaggerSchema("The UTC date and time at which the poll closes. If not specified, the poll never closes")]
	public DateTime? CloseDate { get; init; }

	[SwaggerSchema("true to allow voting for multiple options")]
	public bool MultiSelect { get; init; }

	[SwaggerSchema("The poll options, at least 2")]
	public List<string> Options { get; init; } = [];

	public PollCreate ToPollCreate() => new(Question, CloseDate, MultiSelect, Options);
}
