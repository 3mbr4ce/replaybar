namespace ReplayBar;

public static class AppIcon
{
    static Icon _icon;

    public static Icon Get()
    {
        if (_icon != null) return _icon;
        try { _icon = Icon.ExtractAssociatedIcon(Environment.ProcessPath); }
        catch { }
        return _icon ??= SystemIcons.Application;
    }
}
