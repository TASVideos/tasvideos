namespace TASVideos.Api.Validators;

internal class ForumTopicCreateRequestValidator : AbstractValidator<ForumTopicCreateRequest>
{
	public ForumTopicCreateRequestValidator()
	{
		RuleFor(t => t.Title).NotEmpty().Length(5, 100);
		RuleFor(t => t.Text).NotEmpty();
		RuleFor(t => t.Mood).IsInEnum();
		RuleFor(t => t.Type).IsInEnum();
		RuleFor(t => t.ContentType).IsInEnum();
		RuleFor(t => t.Poll!).SetValidator(new ForumPollRequestValidator()).When(t => t.Poll is not null);
	}
}
