using System.Reflection;

namespace PuzzleBox.Windows.Shell;

/// <summary>
/// 퍼즐 종류 자동 검색: 실행 폴더의 PuzzleBox.*.Gui.dll 에서 IPuzzleModule 구현을 찾아 Mode.Order 순으로.
/// 셸은 종류별 프로젝트를 이름으로 알지 못한다 (참조만 추가하면 붙음).
/// </summary>
public static class ModuleCatalog
{
    public static IReadOnlyList<IPuzzleModule> Discover()
    {
        var list = new List<IPuzzleModule>();
        foreach (var dll in Directory.EnumerateFiles(AppContext.BaseDirectory, "PuzzleBox.*.Gui.dll"))
        {
            Assembly asm;
            try { asm = Assembly.LoadFrom(dll); }
            catch (Exception e) when (e is BadImageFormatException or FileLoadException) { continue; }
            foreach (var t in asm.GetExportedTypes())
            {
                if (t.IsAbstract || !typeof(IPuzzleModule).IsAssignableFrom(t) || t.GetConstructor(Type.EmptyTypes) == null) continue;
                list.Add((IPuzzleModule)Activator.CreateInstance(t)!);
            }
        }
        var dupe = list.GroupBy(m => m.Mode.Id).FirstOrDefault(g => g.Count() > 1);
        if (dupe != null) throw new InvalidOperationException($"퍼즐 종류 Id가 겹칩니다: {dupe.Key}");
        return list.OrderBy(m => m.Mode.Order).ToList();
    }
}
