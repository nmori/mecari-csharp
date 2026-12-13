namespace MeCab;

#pragma warning disable IDE1006 // Naming: functions follow MeCab's C API.

/// <summary>
/// MeCab's C API (<c>mecab.h</c>) as static functions, for code ported from C:
/// <c>mecab_new2</c>, <c>mecab_sparse_tostr</c>, <c>mecab_sparse_tonode</c>,
/// <c>mecab_destroy</c>, <c>mecab_strerror</c>, ... Like the C API, failures
/// return null and the message is available from <see cref="mecab_strerror"/>.
/// <code>
/// using static MeCab.MeCabApi;
/// var mecab = mecab_new2("-Owakati");
/// Console.Write(mecab_sparse_tostr(mecab, "東京都に行きました。"));
/// mecab_destroy(mecab);
/// </code>
/// </summary>
public static class MeCabApi
{
    [ThreadStatic]
    private static string? _lastGlobalError;

    private static readonly System.Runtime.CompilerServices.ConditionalWeakTable<MeCabTagger, string> Errors = new();

    /// <summary><c>mecab_new(argc, argv)</c>; argv[0] is the program name, as in C.</summary>
    public static MeCabTagger? mecab_new(int argc, string[] argv) =>
        Try(null, () => MeCabTagger.Create(argv.Skip(1).Take(Math.Max(0, argc - 1)).ToArray()));

    /// <summary><c>mecab_new2(arg)</c>.</summary>
    public static MeCabTagger? mecab_new2(string arg) => Try(null, () => MeCabTagger.Create(arg));

    public static string mecab_version() => MeCabTagger.Version;

    /// <summary>Last error of <paramref name="mecab"/>, or of the last failed <c>mecab_new*</c> when null.</summary>
    public static string mecab_strerror(MeCabTagger? mecab) =>
        mecab is null ? _lastGlobalError ?? "" : Errors.TryGetValue(mecab, out string? e) ? e : "";

    public static void mecab_destroy(MeCabTagger? mecab) => mecab?.Dispose();

    public static string? mecab_sparse_tostr(MeCabTagger mecab, string str) => Try(mecab, () => mecab.Parse(str));

    /// <summary><c>mecab_sparse_tostr2(mecab, str, len)</c>: the first <paramref name="len"/> chars.</summary>
    public static string? mecab_sparse_tostr2(MeCabTagger mecab, string str, int len) =>
        Try(mecab, () => mecab.Parse(str[..Math.Min(len, str.Length)]));

    public static MeCabNode? mecab_sparse_tonode(MeCabTagger mecab, string str) =>
        Try(mecab, () => mecab.ParseToNode(str));

    public static MeCabNode? mecab_sparse_tonode2(MeCabTagger mecab, string str, int len) =>
        Try(mecab, () => mecab.ParseToNode(str[..Math.Min(len, str.Length)]));

    /// <summary>Mecari returns only the best result; <paramref name="n"/> is ignored.</summary>
    public static string? mecab_nbest_sparse_tostr(MeCabTagger mecab, int n, string str) =>
        Try(mecab, () => mecab.Parse(str));

    private static T? Try<T>(MeCabTagger? mecab, Func<T> f) where T : class
    {
        try
        {
            return f();
        }
        catch (Exception e) when (e is ArgumentException or IOException or Mecari.Deps.Abseil.StatusException)
        {
            if (mecab is null) _lastGlobalError = e.Message;
            else Errors.AddOrUpdate(mecab, e.Message);
            return null;
        }
    }
}
