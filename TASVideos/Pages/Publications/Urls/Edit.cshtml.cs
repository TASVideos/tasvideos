using TASVideos.Core.Services.Wiki;
using TASVideos.Core.Services.Youtube;

namespace TASVideos.Pages.Publications.Urls;

[RequirePermission(PermissionTo.EditPublicationFiles)]
public class EditUrlsModel(
	ApplicationDbContext db,
	IPublications publications,
	IExternalMediaPublisher publisher,
	IYoutubeSync youtubeSync,
	IPublicationMaintenanceLogger publicationMaintenanceLogger,
	IWikiPages wikiPages)
	: BasePageModel
{
	public static List<SelectListItem> AvailableTypes => Enum.GetValues<PublicationUrlType>().ToDropDown();

	[FromRoute]
	public int PublicationId { get; set; }

	[FromRoute]
	public int? UrlId { get; set; }

	[BindProperty]
	public string Title { get; set; } = "";

	public ICollection<PublicationUrl> CurrentUrls { get; set; } = [];

	[StringLength(100)]
	[BindProperty]
	public string? AltTitle { get; set; }

	[BindProperty]
	[Url]
	public string CurrentUrl { get; set; } = "";

	[BindProperty]
	public PublicationUrlType Type { get; set; }

	public bool UseAuthorOnlineWatchingUrl { get; set; }

	public async Task<IActionResult> OnGet()
	{
		var pubData = await db.Publications.Select(p =>
			new
			{
				p.Id,
				p.Title,
				p.Submission!.UseAuthorOnlineWatchingUrl
			})
			.SingleOrDefaultAsync(p => p.Id == PublicationId);
		if (pubData is null)
		{
			return NotFound();
		}

		Title = pubData.Title;
		UseAuthorOnlineWatchingUrl = pubData.UseAuthorOnlineWatchingUrl ?? false;
		CurrentUrls = await publications.GetUrls(PublicationId);

		if (!UrlId.HasValue)
		{
			return Page();
		}

		var url = CurrentUrls.SingleOrDefault(u => u.Id == UrlId.Value);
		if (url?.Url is null)
		{
			return NotFound();
		}

		PublicationId = url.PublicationId;
		AltTitle = url.DisplayName;
		Type = url.Type;
		CurrentUrl = url.Url;

		return Page();
	}

	public async Task<IActionResult> OnPost()
	{
		var publication = await db.Publications
			.Include(p => p.Authors)
			.ThenInclude(pa => pa.Author)
			.Include(p => p.System)
			.Include(p => p.SystemFrameRate)
			.Include(p => p.Game)
			.Include(p => p.GameVersion)
			.Include(p => p.GameGoal)
			.Include(p => p.PublicationUrls)
			.Include(p => p.Submission)
			.Where(p => p.Id == PublicationId)
			.SingleOrDefaultAsync();

		if (publication is null)
		{
			return NotFound();
		}

		CurrentUrls = publication.PublicationUrls;
		UseAuthorOnlineWatchingUrl = publication.Submission!.UseAuthorOnlineWatchingUrl ?? false;

		if (CurrentUrls.Any(u => u.Type == Type && u.Url == CurrentUrl && u.Id != UrlId))
		{
			ModelState.AddModelError($"{nameof(CurrentUrl)}", $"The {Type} URL: {CurrentUrl} already exists");
		}

		if (!ModelState.IsValid)
		{
			return Page();
		}

		string[] logWording;

		PublicationUrl url;
		if (UrlId.HasValue)
		{
			url = CurrentUrls.Single(u => u.Id == UrlId.Value);
			logWording = ["Chang", "chang"];
		}
		else
		{
			url = db.PublicationUrls.Add(new PublicationUrl()).Entity;
			logWording = ["Add", "add"];
		}

		url.PublicationId = PublicationId;
		url.DisplayName = AltTitle;
		url.Type = Type;
		url.Url = CurrentUrl;

		var log = $"{logWording[0]}ed {AltTitle} {Type} URL {CurrentUrl}";
		await publicationMaintenanceLogger.Log(PublicationId, User.GetUserId(), log);
		var result = await db.TrySaveChanges();
		SetMessage(result, log, $"Unable to {logWording[1]} URL.");
		if (result.IsSuccess())
		{
			await publisher.SendPublicationEdit(
				User.Name(), PublicationId, $"{logWording[0]}ed {Type} URL | {Title}");

			if (Type == PublicationUrlType.Streaming && youtubeSync.IsYoutubeUrl(CurrentUrl))
			{
				var publicationWiki = await wikiPages.PublicationPage(PublicationId);
				YoutubeVideo video = new(
					PublicationId,
					publication.CreateTimestamp,
					CurrentUrl,
					AltTitle,
					publication.GenerateTitle(true),
					publicationWiki!,
					publication.System!.Code,
					publication.Authors.OrderBy(pa => pa.Ordinal).Select(pa => pa.Author!.UserName),
					publication.ObsoletedById);
				await youtubeSync.SyncYouTubeVideo(video);
			}
		}

		return RedirectToPage("List", new { PublicationId });
	}
}
