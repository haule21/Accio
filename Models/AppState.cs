namespace Accio.Models;

/// <summary>
/// %AppData%\Accio\state.json 에 영속화되는 사용자 상태.
/// 실제 쿼리 파일에는 영향을 주지 않는 메타데이터만 보관한다.
/// </summary>
public class AppState
{
    public string? LastRootPath { get; set; }

    /// <summary>"주소로 연결"로 입력한 원래 주소 (빈 공간 메뉴의 "주소로 이동"에 사용). 폴더를 직접 고르면 null.</summary>
    public string? LastSourceAddress { get; set; }

    public bool IsPinned { get; set; }

    public WindowBounds? WindowBounds { get; set; }

    /// <summary>부모 폴더의 상대 경로 -> 그 아래 항목들의 사용자 지정 순서(이름 목록).</summary>
    public Dictionary<string, List<string>> CustomOrder { get; set; } = new();

    /// <summary>논리적으로 숨긴(삭제가 아닌) 항목들의 상대 경로 집합.</summary>
    public HashSet<string> HiddenPaths { get; set; } = new();
}

public class WindowBounds
{
    public int X { get; set; }
    public int Y { get; set; }
    public int Width { get; set; }
    public int Height { get; set; }
}
