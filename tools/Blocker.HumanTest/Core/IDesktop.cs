namespace Blocker.HumanTest.Core;

public interface IDesktop
{
    void Launch();

    bool TryClick(string name);

    bool TryType(string field, string text);

    void PressKey(string key);

    bool HasText(string text);

    void Screenshot(string name);

    string Describe();
}
