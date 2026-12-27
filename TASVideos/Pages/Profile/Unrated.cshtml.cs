using TASVideos.Common;

namespace TASVideos.Pages.Profile;

[RequirePermission(PermissionTo.RateMovies)]
public class UnratedModel(ApplicationDbContext db) : BasePageModel
{
	[FromQuery]
	public UnratedRequest Search { get; set; } = new();

	public PageOf<UnratedMovie, UnratedRequest> UnratedMovies { get; set; } = new([], new());

	public async Task OnGet()
	{
		var userId = User.GetUserId();
		UnratedMovies = await db.Publications
			.ThatAreCurrent()
			.Where(p => p.PublicationRatings.All(pr => pr.UserId != userId))
			.Select(p => new UnratedMovie
			{
				Id = p.Id,
				SystemCode = p.System!.Code,
				Title = p.Title,
				Frames = p.Frames,
				FrameRate = p.SystemFrameRate != null ? p.SystemFrameRate.FrameRate : 60,
				Time = p.Frames / (p.SystemFrameRate == null ? 60 : p.SystemFrameRate.FrameRate),
				OverallRating = p.PublicationRatings
					.Where(pr => !p.Authors.Select(a => a.UserId).Contains(pr.UserId))
					.Where(pr => pr.User!.UseRatings)
					.Average(pr => (double?)pr.Value),
				RatingCount = p.PublicationRatings
					.Where(pr => !p.Authors.Select(a => a.UserId).Contains(pr.UserId))
					.Where(pr => pr.User!.UseRatings)
					.Count(),
				Date = p.CreateTimestamp,
			})
			.SortedPageOf(Search);
	}

	public class UnratedMovie : ITimeable
	{
		public int Id { get; init; }

		[Sortable]
		public DateTime Date { get; init; }

		[Sortable]
		public string SystemCode { get; init; } = "";

		[Sortable]
		public string Title { get; init; } = "";

		[TableIgnore]
		public int Frames { get; init; }

		[TableIgnore]
		public double FrameRate { get; init; }

		[Sortable]
		[Display(Name = "Time")]
		public double Time { get; init; }

		[Sortable]
		[Display(Name = "Overall Rating")]
		public double? OverallRating { get; init; }

		[Sortable]
		[Display(Name = "Rating Count")]
		public int RatingCount { get; init; }
	}

	[PagingDefaults(PageSize = 50, Sort = "-Date")]
	public class UnratedRequest : PagingModel;
}
