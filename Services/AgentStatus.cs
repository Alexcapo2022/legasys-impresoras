namespace Legasys.PrintBridge.Services;

public sealed class AgentStatus
{
    private readonly object _sync = new();
    private string _text = "Iniciando…";

    public string Text
    {
        get { lock (_sync) return _text; }
    }

    public void Set(string value)
    {
        lock (_sync) _text = value;
    }
}
