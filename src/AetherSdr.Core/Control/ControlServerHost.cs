namespace AetherSdr.Core.Control;

public sealed record ControlServerOptions(
    bool ApiEnabled,
    int ApiPort,
    bool TciEnabled,
    int TciPort,
    bool CatEnabled,
    int CatPort,
    string? ControlToken = null);

public sealed class ControlServerHost : IDisposable
{
    private ControlApiServer? _api;
    private TciServer? _tci;
    private CatServer? _cat;

    public bool ApiRunning => _api?.IsRunning == true;
    public bool TciRunning => _tci?.IsRunning == true;
    public bool CatRunning => _cat?.IsRunning == true;
    public ControlServerOptions? ActiveOptions { get; private set; }
    public event Action<string>? Error;

    public void Configure(IControlHandler handler, ControlServerOptions options)
    {
        var oldApi = _api;
        var oldTci = _tci;
        var oldCat = _cat;
        var oldOptions = ActiveOptions;
        var hadRunningServers = oldApi != null || oldTci != null || oldCat != null;

        if (hadRunningServers && PortsOverlap(oldOptions, options))
        {
            DetachErrors(oldApi, oldTci, oldCat);
            _api = null;
            _tci = null;
            _cat = null;
            ActiveOptions = null;
            DisposeServers(oldApi, oldTci, oldCat);
            try
            {
                StartServers(handler, options, out var api, out var tci, out var cat);
                _api = api;
                _tci = tci;
                _cat = cat;
                ActiveOptions = options;
                AttachErrors();
            }
            catch (Exception ex)
            {
                if (oldOptions != null)
                {
                    try
                    {
                        StartServers(handler, oldOptions, out var restoredApi, out var restoredTci, out var restoredCat);
                        _api = restoredApi;
                        _tci = restoredTci;
                        _cat = restoredCat;
                        ActiveOptions = oldOptions;
                        AttachErrors();
                    }
                    catch (Exception rollbackEx)
                    {
                        throw new AggregateException(
                            "New control configuration failed and the previous configuration could not be restored.",
                            ex,
                            rollbackEx);
                    }

                    throw new InvalidOperationException(
                        $"New control configuration failed: {ex.Message} Previous configuration restored.",
                        ex);
                }

                throw;
            }

            return;
        }

        StartServers(handler, options, out var newApi, out var newTci, out var newCat);
        DetachErrors(oldApi, oldTci, oldCat);
        DisposeServers(oldApi, oldTci, oldCat);
        _api = newApi;
        _tci = newTci;
        _cat = newCat;
        ActiveOptions = options;
        AttachErrors();
    }

    public void Stop()
    {
        DetachErrors(_api, _tci, _cat);
        DisposeServers(_api, _tci, _cat);
        _api = null;
        _tci = null;
        _cat = null;
        ActiveOptions = null;
    }

    public void Dispose() => Stop();

    private static void StartServers(
        IControlHandler handler,
        ControlServerOptions options,
        out ControlApiServer? api,
        out TciServer? tci,
        out CatServer? cat)
    {
        api = null;
        tci = null;
        cat = null;
        try
        {
            if (options.ApiEnabled)
            {
                api = new ControlApiServer(handler, options.ApiPort, options.ControlToken);
                api.Start();
            }

            if (options.TciEnabled)
            {
                tci = new TciServer(handler, options.TciPort, options.ControlToken);
                tci.Start();
            }

            if (options.CatEnabled)
            {
                cat = new CatServer(handler, options.CatPort);
                cat.Start();
            }
        }
        catch
        {
            DisposeServers(api, tci, cat);
            api = null;
            tci = null;
            cat = null;
            throw;
        }
    }

    private static void DisposeServers(ControlApiServer? api, TciServer? tci, CatServer? cat)
    {
        try { api?.Stop(); } catch { }
        try { tci?.Stop(); } catch { }
        try { cat?.Stop(); } catch { }
        api?.Dispose();
        tci?.Dispose();
        cat?.Dispose();
    }

    private static bool PortsOverlap(ControlServerOptions? oldOptions, ControlServerOptions next)
    {
        if (oldOptions == null) return false;
        var oldPorts = new HashSet<int>();
        if (oldOptions.ApiEnabled) oldPorts.Add(oldOptions.ApiPort);
        if (oldOptions.TciEnabled) oldPorts.Add(oldOptions.TciPort);
        if (oldOptions.CatEnabled) oldPorts.Add(oldOptions.CatPort);
        if (next.ApiEnabled && oldPorts.Contains(next.ApiPort)) return true;
        if (next.TciEnabled && oldPorts.Contains(next.TciPort)) return true;
        if (next.CatEnabled && oldPorts.Contains(next.CatPort)) return true;
        return false;
    }

    private void AttachErrors()
    {
        if (_api != null) _api.Error += OnApiError;
        if (_tci != null) _tci.Error += OnTciError;
        if (_cat != null) _cat.Error += OnCatError;
    }

    private void DetachErrors(ControlApiServer? api, TciServer? tci, CatServer? cat)
    {
        if (api != null) api.Error -= OnApiError;
        if (tci != null) tci.Error -= OnTciError;
        if (cat != null) cat.Error -= OnCatError;
    }

    private void OnApiError(string message) => Error?.Invoke("API: " + message);
    private void OnTciError(string message) => Error?.Invoke("TCI: " + message);
    private void OnCatError(string message) => Error?.Invoke("CAT: " + message);
}
