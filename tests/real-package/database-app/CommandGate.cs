public sealed class CommandGate
{
    private readonly TaskCompletionSource _commandSent = new(TaskCreationOptions.RunContinuationsAsynchronously);

    public Task CommandSent => _commandSent.Task;

    public void MarkCommandSent() => _commandSent.TrySetResult();
}
