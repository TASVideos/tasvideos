using TASVideos.Data.Entity.Forum;

namespace TASVideos.Pages.Forum.Topics;

[RequirePermission(PermissionTo.CreateForumTopics)]
public class CreateModel(
	IUserManager userManager,
	ApplicationDbContext db,
	IForumService forumService,
	IForumPostService forumPostService)
	: BaseForumModel
{
	[FromRoute]
	public int ForumId { get; set; }

	[BindProperty]
	public string ForumName { get; set; } = "";

	[BindProperty]
	[StringLength(100, MinimumLength = 5)]
	public string Title { get; init; } = "";

	[BindProperty]
	public string Post { get; init; } = "";

	[BindProperty]
	public ForumTopicType Type { get; set; } = ForumTopicType.Regular;

	[BindProperty]
	public ForumTopicContentType ContentType { get; set; } = ForumTopicContentType.Regular;

	[BindProperty]
	public ForumPostMood Mood { get; init; } = ForumPostMood.Normal;

	[BindProperty]
	public AddEditPollModel.PollCreate Poll { get; set; } = new();

	[BindProperty]
	public bool WatchTopic { get; set; } = true;

	public AvatarUrls UserAvatars { get; set; } = new(null, null);

	public string BackupSubmissionDeterminator { get; set; } = "";

	public async Task<IActionResult> OnGet()
	{
		var seeRestricted = User.Has(PermissionTo.SeeRestrictedForums);
		var forum = await db.Forums
			.ExcludeRestricted(seeRestricted)
			.Where(f => f.Id == ForumId)
			.Select(f => new { f.Name, f.CanCreateTopics })
			.SingleOrDefaultAsync();

		if (forum is null)
		{
			return NotFound();
		}

		if (!forum.CanCreateTopics)
		{
			return AccessDenied();
		}

		ForumName = forum.Name;
		UserAvatars = await forumService.UserAvatars(User.GetUserId());

		var user = await userManager.GetRequiredUser(User);
		WatchTopic = user.AutoWatchTopic switch
		{
			UserPreference.Auto => true,
			UserPreference.Always => true,
			UserPreference.Never => false,
			_ => true
		};

		BackupSubmissionDeterminator = (await forumService.GetTopicCountInForum(User.GetUserId(), ForumId)).ToString();

		return Page();
	}

	public async Task<IActionResult> OnPost()
	{
		if (Poll.HasAnyField)
		{
			if (string.IsNullOrEmpty(Poll.Question))
			{
				ModelState.AddModelError($"{nameof(Poll.Question)}", "The Question field is required.");
			}

			if (!Poll.OptionsAreValid)
			{
				ModelState.AddModelError($"{nameof(Poll.PollOptions)}", "Enter at least 2 options. Each option must be a string with a maximum length of 250.");
				return Page();
			}
		}

		if (!ModelState.IsValid)
		{
			UserAvatars = await forumService.UserAvatars(User.GetUserId());
			return Page();
		}

		if (!User.Has(PermissionTo.SetTopicType))
		{
			Type = ForumTopicType.Regular;
			ContentType = ForumTopicContentType.Regular;
		}

		var poll = User.Has(PermissionTo.CreateForumPolls) && Poll.IsValid
			? new PollCreate(Poll.Question, Poll.CloseDate, Poll.MultiSelect, Poll.PollOptions)
			: null;

		var result = await forumPostService.CreateTopic(User, new NewForumTopic(ForumId, Title, Post, Mood, Type, ContentType, poll, WatchTopic, IpAddress));

		return result.Status switch
		{
			ForumTopicCreateStatus.ForumNotFound => NotFound(),
			ForumTopicCreateStatus.AccessDenied => AccessDenied(),
			_ => RedirectToPage("Index", new { Id = result.TopicId })
		};
	}
}
