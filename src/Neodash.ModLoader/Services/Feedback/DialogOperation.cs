using Neodash_Mod_Loader.Models;

namespace Neodash_Mod_Loader.Services;

/// <summary>Builds one dialog-backed operation with ordered prerequisites.</summary>
public sealed class DialogOperation(IUserDialogs dialogs, string title)
{
    private readonly List<Func<Task<bool>>> _prerequisites = [];
    private bool _allowCancellation = true;

    public DialogOperation When(Func<Task<bool>> prerequisite)
    {
        _prerequisites.Add(prerequisite);
        return this;
    }

    public DialogOperation Confirm(string title, string message, string primary) =>
        When(() => dialogs.ConfirmAsync(title, message, primary));

    public DialogOperation WithoutCancellation()
    {
        _allowCancellation = false;
        return this;
    }

    public async Task<bool> RunAsync(Func<IProgress<OperationProgress>, CancellationToken, Task> action)
    {
        foreach (var prerequisite in _prerequisites)
        {
            if (!await prerequisite())
                return false;
        }

        return await dialogs.RunAsync(title, action, _allowCancellation);
    }
}
