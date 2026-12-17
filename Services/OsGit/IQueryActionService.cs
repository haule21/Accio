using System.Collections.Generic;
using System.Threading.Tasks;

namespace Accio.Services.OsGit;

/// <summary>
/// OS 및 Git 연동 액션(클립보드 조합, 되돌리기, Git 동기화)을 제공하는 서비스.
/// Worker 1(Core)/Worker 2/Worker 4가 이 인터페이스를 통해 소비한다.
/// </summary>
public interface IQueryActionService
{
    /// <summary>
    /// 선택된 파일들을 원본 인코딩/줄바꿈을 보존하며 주석 헤더와 함께 하나의 텍스트로 병합한다.
    /// </summary>
    string BuildCombinedQuery(IEnumerable<string> fullPaths, string rootPath);

    /// <summary>
    /// 텍스트를 클립보드로 복사한다.
    /// </summary>
    void CopyToClipboard(string text);

    /// <summary>
    /// 파일을 Git(저장소 내부) 또는 백업(저장소 외부)을 이용해 되돌린다.
    /// </summary>
    Task<(bool Success, string Message)> RevertFileAsync(string fullPath);

    /// <summary>
    /// Git 저장소를 동기화(pull, 옵션에 따라 push)한다.
    /// </summary>
    Task<(bool Success, string Message)> SyncGitAsync(string rootPath, bool push = false);

    /// <summary>
    /// Git 저장소 주소(브랜치/하위 폴더가 포함된 웹 주소도 가능)를 받아
    /// %LocalAppData%\Accio\repos 아래에 clone(이미 있으면 pull)하고, 쿼리 루트로 쓸 로컬 경로를 돌려준다.
    /// </summary>
    Task<(bool Success, string Message, string? RootPath)> ConnectRepositoryAsync(string repositoryUrl);
}
