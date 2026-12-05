using System.Runtime.InteropServices;

namespace Monstertacle.Local;

internal sealed class OperatorInterrupt : IDisposable
{
    private readonly CancellationTokenSource source = new();
    internal CancellationToken Token => source.Token;

    internal void Cancel(PosixSignalContext signal)
    {
        signal.Cancel = true;
        source.Cancel();
    }

    public void Dispose() => source.Dispose();
}
