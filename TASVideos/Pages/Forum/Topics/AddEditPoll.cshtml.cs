using TASVideos.Data.Entity.Forum;

namespace TASVideos.Pages.Forum.Topics;

[RequirePermission(PermissionTo.CreateForumPolls)]
public class AddEditPollModel(ApplicationDbContext db, IForumPostService forumPostService) : BaseForumModel
{
	[FromRoute]
	public int TopicId { get; set; }

	public string TopicTitle { get; set; } = "";

	public int? PollId { get; set; }

	[BindProperty]
	public PollCreate Poll { get; set; } = new();

	public async Task<IActionResult> OnGet()
	{
		var topic = await db.ForumTopics
			.Include(t => t.Poll)
			.ThenInclude(p => p!.PollOptions)
			.ThenInclude(o => o.Votes)
			.ExcludeRestricted(UserCanSeeRestricted)
			.SingleOrDefaultAsync(t => t.Id == TopicId);

		if (topic is null)
		{
			return NotFound();
		}

		TopicTitle = topic.Title;

		if (topic.Poll is not null)
		{
			Poll = new PollCreate
			{
				MultiSelect = topic.Poll.MultiSelect,
				Question = topic.Poll.Question,
				CloseDate = topic.Poll.CloseDate,
				PollOptions = topic.Poll.PollOptions
					.OrderBy(o => o.Ordinal)
					.Select(o => o.Text)
					.ToList(),
				HasVotes = topic.Poll.PollOptions.SelectMany(o => o.Votes).Any()
			};

			PollId = topic.PollId;
		}

		return Page();
	}

	public async Task<IActionResult> OnPost()
	{
		if (string.IsNullOrEmpty(Poll.Question))
		{
			ModelState.AddModelError($"{nameof(Poll)}.{nameof(Poll.Question)}", "The Question field is required.");
		}

		if (!Poll.OptionsAreValid)
		{
			ModelState.AddModelError($"{nameof(Poll)}.{nameof(Poll.PollOptions)}", "Enter at least 2 options. Each option must be a string with a maximum length of 250.");
			return Page();
		}

		if (!ModelState.IsValid)
		{
			return Page();
		}

		var poll = new Core.Services.PollCreate(Poll.Question, Poll.CloseDate, Poll.MultiSelect, Poll.PollOptions);
		var result = await forumPostService.EditPoll(User, TopicId, poll);
		if (result.Status == ForumPollSaveStatus.PollNotFound)
		{
			result = await forumPostService.CreatePoll(User, TopicId, poll);
		}
		else if (result.Status is ForumPollSaveStatus.Success or ForumPollSaveStatus.ConcurrencyFailure or ForumPollSaveStatus.UpdateFailure)
		{
			SetMessage(result.Status == ForumPollSaveStatus.Success, "Poll edited", "Unable to edit existing poll");
		}

		return result.Status switch
		{
			ForumPollSaveStatus.TopicNotFound => NotFound(),
			ForumPollSaveStatus.AccessDenied => AccessDenied(),
			_ => RedirectToPage("Index", new { Id = TopicId })
		};
	}

	public class PollCreate
	{
		[StringLength(200, MinimumLength = 8)]
		public string? Question { get; init; }

		public DateTime? CloseDate { get; init; }

		public bool MultiSelect { get; init; }

		public List<string> PollOptions { get; init; } = ["", ""];

		public bool IsValid =>
			!string.IsNullOrWhiteSpace(Question)
			&& Question.Length <= 200
			&& OptionsAreValid;

		public bool OptionsAreValid =>
			PollOptions.Count(o => !string.IsNullOrWhiteSpace(o)) > 1
			&& PollOptions.All(o => o.Length <= 250);

		public bool HasAnyField => !string.IsNullOrWhiteSpace(Question)
			|| CloseDate.HasValue
			|| PollOptions.Any(o => !string.IsNullOrWhiteSpace(o));

		public bool HasVotes { get; set; }
	}
}
