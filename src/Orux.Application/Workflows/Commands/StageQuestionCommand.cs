using System.Text.Json;
using static Orux.Application.Runs.RunFacts;

namespace Orux.Application.Workflows.Commands;

internal sealed record StageQuestionCommand(
    string Run,
    string Visit,
    string Block,
    string Kind,
    string Title,
    string Description,
    string[] Choices)
    : ICommand<int>;

internal sealed class StageQuestionHandler(IInteractionStore questions)
    : ISyncCommandHandler<StageQuestionCommand, int>
{
    /// <inheritdoc />
    public Result<int> Handle(StageQuestionCommand message, CancellationToken cancellation)
    {
        return Result<int>.Success(questions.StageQuestion(
            message.Visit,
            message.Run,
            message.Block,
            message.Kind switch
            {
                "Text input" => "text",
                "Confirmation" => "confirm",
                _ => "choice",
            },
            message.Title,
            message.Description,
            JsonSerializer.Serialize(message.Choices),
            Now(),
            DateTimeOffset.UtcNow.AddHours(1).ToString("O")));
    }
}
