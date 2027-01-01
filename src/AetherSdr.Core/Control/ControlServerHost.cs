namespace AetherSdr.Core.Control;

public sealed record ControlServerOptions(
    bool ApiEnabled,
    int ApiPort,
    bool TciEnabled,
    int TciPort,
    bool CatEnabled,
    int CatPort);

public sealed class ControlServerHost : IDisposable
{
    private ControlApiServer? _api;
    private TciServer? _tci;
    private CatServer? _cat;

    public bool ApiRunning => _api?.IsRunning == true;
    public bool TciRunning => _tci?.IsRunning == true;
    public bool CatRunning => _cat?.IsRunning == true;

    public void Configure(IControlHandler handler, ControlServerOptions options)
    {
        Stop();
        try
        {
            if (options.ApiEnabled)
            {
                _api = new ControlApiServer(handler, options.ApiPort);
                _api.Start();
            }

            if (options.TciEnabled)
            {
                _tci = new TciServer(handler, options.TciPort);
                _tci.Start();
            }

            if (options.CatEnabled)
            {
                _cat = new CatServer(handler, options.CatPort);
                _cat.Start();
            }
        }
        catch
        {
            Stop();
            throw;
        }
    }

    public void Stop()
    {
        try { _api?.Stop(); } catch { }
        try { _tci?.Stop(); } catch { }
        try { _cat?.Stop(); } catch { }
        _api?.Dispose();
        _tci?.Dispose();
        _cat?.Dispose();
        _api = null;
        _tci = null;
        _cat = null;
    }

    public void Dispose() => Stop();
}
