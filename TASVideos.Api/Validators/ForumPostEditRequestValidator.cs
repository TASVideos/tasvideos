namespace TASVideos.Api.Validators;

internal class ForumPostEditRequestValidator : AbstractValidator<ForumPostEditRequest>
{
	public ForumPostEditRequestValidator()
	{
		RuleFor(p => p.TopicTitle).MaximumLength(500);
		RuleFor(p => p.Subject).MaximumLength(150);
		RuleFor(p => p.Text).NotEmpty();
		RuleFor(p => p.Mood).IsInEnum();
	}
}
