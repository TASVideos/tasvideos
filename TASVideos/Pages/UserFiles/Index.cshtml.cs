using System.Text;

namespace TASVideos.Pages.UserFiles;

[AllowAnonymous]
public class IndexModel(ApplicationDbContext db, IExternalMediaPublisher publisher) : BasePageModel
{
	public List<UserMovie> LatestMovies { get; set; } = [];
	public List<(string Key, string Label, IEnumerable<GameWithMovie> Games)> GroupedGames { get; set; } = [];
	public List<Uncataloged.UncatalogedViewModel> UncatalogedFiles { get; set; } = [];

	public async Task OnGet()
	{
		LatestMovies = await db.UserFiles
			.ThatArePublic()
			.ByRecentlyUploaded()
			.ToUserMovieListModel()
			.Take(10)
			.ToListAsync();
		var gamesWithMovies = await db.Games
			.Where(g => g.UserFiles.Any(uf => !uf.Hidden))
			.Select(g => new GameWithMovie(
				g.Id,
				g.DisplayName,
				g.UserFiles.Select(uf => uf.UploadTimestamp).ToList()))
			.ToListAsync();
		GroupedGames = [
			.. gamesWithMovies
				.GroupBy(g =>
				{
					var c = g.GameName[..1]
						.Normalize(NormalizationForm.FormD)
						[0]; // first char w/o diacritics (with apologies to non-English languages)
					return char.IsAscii(c)
						? char.IsAsciiLetterOrDigit(c)
							? char.IsAsciiDigit(c)
								? '#'
								: char.ToUpperInvariant(c)
							: '@'
						: '?';
				})
				.Select(grouping => (
					grouping.Key switch
					{
						'?' => "zz-unk",
						'@' => "zz-sym",
						'#' => "zz-num",
						_ => grouping.Key.ToString(),
					},
					grouping.Key.ToString(),
					grouping.AsEnumerable()
				))
				.OrderBy(tuple => tuple.Item1)
		];
		UncatalogedFiles = await db.UserFiles
			.Where(uf => uf.GameId == null)
			.ThatArePublic()
			.ByRecentlyUploaded()
			.ToUnCatalogedModel()
			.Take(25)
			.ToListAsync();
	}

	public async Task<IActionResult> OnPostDelete(long fileId)
	{
		var userFile = await db.UserFiles.SingleOrDefaultAsync(u => u.Id == fileId);
		if (userFile is not null)
		{
			if (User.GetUserId() == userFile.AuthorId
				|| User.Has(PermissionTo.EditUserFiles))
			{
				db.UserFiles.Remove(userFile);

				SetMessage(await db.TrySaveChanges(), $"{userFile.FileName} deleted", $"Unable to delete {userFile.FileName}");
			}
		}

		return BaseReturnUrlRedirect();
	}

	public async Task<IActionResult> OnPostComment(long fileId, string comment)
	{
		if (User.Has(PermissionTo.CreateForumPosts)
			&& !string.IsNullOrWhiteSpace(comment))
		{
			var userFile = await db.UserFiles.SingleOrDefaultAsync(u => u.Id == fileId);
			if (userFile is not null)
			{
				db.UserFileComments.Add(new UserFileComment
				{
					UserFileId = fileId,
					Text = comment,
					UserId = User.GetUserId(),
					Ip = IpAddress,
					CreationTimeStamp = DateTime.UtcNow
				});

				await db.SaveChangesAsync();
				await SendUserFile(userFile, $"New [user file]({{0}}) comment by {User.Name()}");
			}
		}

		return BaseReturnUrlRedirect();
	}

	public async Task<IActionResult> OnPostEditComment(long commentId, string comment)
	{
		if (User.Has(PermissionTo.CreateForumPosts)
			&& !string.IsNullOrWhiteSpace(comment))
		{
			var fileComment = await db.UserFileComments
				.Include(c => c.UserFile)
				.SingleOrDefaultAsync(u => u.Id == commentId);

			if (fileComment is not null)
			{
				if (User.Has(PermissionTo.EditUsersForumPosts) || fileComment.UserId == User.GetUserId())
				{
					fileComment.Text = comment;

					var result = await db.TrySaveChanges();
					SetMessage(result, "Comment edited", "Unable to edit comment");
					if (result.IsSuccess())
					{
						await SendUserFile(fileComment.UserFile!, $"[User file]({{0}}) comment edited by {User.Name()}");
					}
				}
			}
		}

		return BaseReturnUrlRedirect();
	}

	public async Task<IActionResult> OnPostDeleteComment(long commentId)
	{
		if (User.Has(PermissionTo.CreateForumPosts))
		{
			var fileComment = await db.UserFileComments
				.Include(c => c.UserFile)
				.Include(c => c.User)
				.SingleOrDefaultAsync(u => u.Id == commentId);

			if (fileComment is not null)
			{
				if (User.Has(PermissionTo.DeleteForumPosts) || fileComment.UserId == User.GetUserId())
				{
					db.UserFileComments.Remove(fileComment);
					var result = await db.TrySaveChanges();
					SetMessage(result, "Comment deleted", "Unable to delete comment");
					if (result.IsSuccess())
					{
						await SendUserFile(fileComment.UserFile!, $"[User file]({{0}}) comment DELETED by {User.Name()}");
					}
				}
			}
		}

		return BaseReturnUrlRedirect();
	}

	private async Task SendUserFile(UserFile file, string message) => await publisher.SendUserFile(
		file.Hidden, message, file.Id, file.Title);

	public record UserWithMovie(string UserName, DateTime Latest);

	public record GameWithMovie(int GameId, string GameName, List<DateTime> Dates)
	{
		public DateTime Latest => Dates.Max();
	}

	public record UserMovie(long Id, string Author, DateTime UploadTimestamp, string FileName, string Title);
}
