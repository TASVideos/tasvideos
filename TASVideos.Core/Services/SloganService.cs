using TASVideos.Core.Services.Wiki;

namespace TASVideos.Core.Services;

public interface ISloganService
{
	Task<string> GetRandomSubtitle();
	Task<string> GetRandomSlogan();
}

public class SloganService(IWikiPages wikiPages) : ISloganService
{
	private readonly List<string> _subtitles = ["Tool-assisted speedruns", "Tool-assisted superplays"];
	public async Task<string> GetRandomSubtitle()
	{
		return _subtitles.AtRandom();
	}

	public async Task<string> GetRandomSlogan()
	{
		var sloganPage = await wikiPages.Page(SystemWiki.SloganList);
		if (sloganPage is null)
		{
			return "";
		}

		var slogans = sloganPage.Markup.Split(["\r\n", "\r", "\n"], StringSplitOptions.RemoveEmptyEntries);
		if (slogans.Length == 0)
		{
			return "";
		}

		return slogans.AtRandom();
	}
}
