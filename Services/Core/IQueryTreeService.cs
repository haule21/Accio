using Accio.Models;

namespace Accio.Services.Core;

/// <summary>
/// 쿼리 파일 트리 및 사용자 상태를 관리하는 서비스 계약.
/// INTERFACE_CONTRACT.md 기준으로 시그니처를 고정한다.
/// </summary>
public interface IQueryTreeService
{
    QueryNode LoadTree(string rootPath);

    void SaveCustomOrder(string parentRelPath, List<string> orderedNames);

    void HidePath(string relPath);

    AppState LoadState();

    void SaveState(AppState state);

    event Action TreeChanged;
}
