namespace TASVideos.Api.Validators;

internal class ForumPostCreateRequestValidator : AbstractValidator<ForumPostCreateRequest>
{
	public ForumPostCreateRequestValidator()
	{
		RuleFor(p => p.Subject).MaximumLength(150);
		RuleFor(p => p.Text).NotEmpty();
		RuleFor(p => p.Mood).IsInEnum();
	}
}
