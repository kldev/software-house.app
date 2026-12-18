using Microsoft.AspNetCore.Components;
using SoftHouse.Web.Api;
using SoftHouse.Web.Features.SignIn;
using SoftHouse.Web.Session;

namespace SoftHouse.Web.Components.Ui;

/// <summary>
/// A component that calls the API: the calls stop when it goes away, a refusal becomes <see cref="Errors"/>, and an
/// ended session leads to the sign-in page and back.
/// </summary>
public abstract class ApiComponent : ComponentBase, IDisposable
{
    private readonly CancellationTokenSource _gone = new();

    [Inject]
    private NavigationManager Navigation { get; set; } = null!;

    /// <summary>What went wrong, for a form that shows it beside its fields (<see cref="FormErrors"/>).</summary>
    protected Refusal Refusal { get; private set; } = Refusal.None;

    protected IReadOnlyList<string> Errors => Refusal.Messages;

    public void Dispose()
    {
        _gone.Cancel();
        _gone.Dispose();
        GC.SuppressFinalize(this);
    }

    /// <summary>What was refused is not on the screen any more, as when a form turns to something else.</summary>
    protected void ForgetRefusal() => Refusal = Refusal.None;

    /// <summary>True when the call went through.</summary>
    protected async Task<bool> CallAsync(Func<CancellationToken, Task> call)
    {
        var gone = _gone.Token;
        Refusal = Refusal.None;
        try
        {
            await call(gone);
            return true;
        }
        catch (Exception) when (gone.IsCancellationRequested)
        {
            return false;
        }
        catch (SessionEndedException)
        {
            Navigation.ToSignIn();
            return false;
        }
        catch (Exception exception) when (ApiErrors.IsTokenRefused(exception))
        {
            Navigation.ToSignIn(again: true);
            return false;
        }
        catch (Exception exception) when (ApiErrors.IsFailedCall(exception))
        {
            Refusal = ApiErrors.Describe(exception);
            return false;
        }
    }
}
