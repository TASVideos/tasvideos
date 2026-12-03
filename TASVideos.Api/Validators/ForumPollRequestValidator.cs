namespace TASVideos.Api.Validators;

internal class ForumPollRequestValidator : AbstractValidator<ForumPollRequest>
{
	public ForumPollRequestValidator()
	{
		RuleFor(p => p.Question).NotEmpty().Length(8, 200);
		RuleFor(p => p.Options).Must(o => o.Count >= 2).WithMessage("A poll must have at least 2 options.");
		RuleForEach(p => p.Options).NotEmpty().MaximumLength(250);
	}
}
