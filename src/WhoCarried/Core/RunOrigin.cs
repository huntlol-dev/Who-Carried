namespace WhoCarried.Core;

public sealed class RunOrigin
{
    private bool? _loaded;

    public void SetUpNew() => _loaded = false;

    public void SetUpSaved() => _loaded = true;

    public bool TakeLoadedFromSave(int numReloads)
    {
        bool loaded = _loaded ?? numReloads > 0;
        _loaded = null;
        return loaded;
    }
}
