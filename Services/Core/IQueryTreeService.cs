using Accio.Models;

namespace Accio.Services.Core;

public interface IQueryTreeService
{
    QueryNode LoadTree(string rootPath);

    void SaveCustomOrder(string parentRelPath, List<string> orderedNames);

    void HidePath(string relPath);

    AppState LoadState();

    void SaveState(AppState state);

    event Action TreeChanged;
}
