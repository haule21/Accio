using System.Text.Json;
using Accio.Models;

namespace Accio.Services.Core;

/// <summary>
/// %AppData%\Accio\state.json 읽기/쓰기를 담당한다.
/// 쓰기는 임시 파일에 먼저 기록한 뒤 교체(Replace)하여 중단/크래시로 인한 파일 손상을 방지한다.
/// </summary>
public class StateManager
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
    };

    private readonly string _stateFilePath;

    public StateManager()
        : this(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Accio", "state.json"))
    {
    }

    public StateManager(string stateFilePath)
    {
        _stateFilePath = stateFilePath;
    }

    public AppState LoadState()
    {
        if (!File.Exists(_stateFilePath))
        {
            return new AppState();
        }

        try
        {
            var json = File.ReadAllText(_stateFilePath);
            var state = JsonSerializer.Deserialize<AppState>(json, JsonOptions);
            return state ?? new AppState();
        }
        catch (Exception ex) when (ex is IOException or JsonException or UnauthorizedAccessException)
        {
            return new AppState();
        }
    }

    public void SaveState(AppState state)
    {
        var directory = Path.GetDirectoryName(_stateFilePath);
        if (!string.IsNullOrEmpty(directory))
        {
            Directory.CreateDirectory(directory);
        }

        var json = JsonSerializer.Serialize(state, JsonOptions);

        var tempFilePath = _stateFilePath + "." + Guid.NewGuid().ToString("N") + ".tmp";
        File.WriteAllText(tempFilePath, json);

        if (File.Exists(_stateFilePath))
        {
            File.Replace(tempFilePath, _stateFilePath, null);
        }
        else
        {
            File.Move(tempFilePath, _stateFilePath);
        }
    }
}
