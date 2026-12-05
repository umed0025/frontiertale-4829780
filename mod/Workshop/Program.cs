using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Nodes;
using Steamworks;

namespace FrontierTaleJapanese.Workshop;

/// <summary>
/// Workshop の作品ページの題名と説明を、manifest.json の "workshop" の内容に合わせて言語ごとに読み書きする。
/// ゲームの「ワークショップに公開」は、公開した時のゲームの言語の説明しか送れず、更新のたびにそれを上書きする。
/// このツールは MOD のファイルには触れず、言語ごとの題名と説明だけを扱う。
/// </summary>
internal static class Program
{
    private const string AppId = "4829780";
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(60);

    private static int Main(string[] args)
    {
        Console.OutputEncoding = Encoding.UTF8;
        if (args.Length != 2 || (args[0] != "pull" && args[0] != "push"))
        {
            Console.Error.WriteLine("使い方: WorkshopText pull|push <manifest.json のパス>");
            Console.Error.WriteLine("  pull: 作品ページの題名と説明を、言語ごとに manifest.json の workshop へ書き出す");
            Console.Error.WriteLine("  push: manifest.json の workshop の題名と説明を、言語ごとに作品ページへ送る");
            return 2;
        }
        string manifestPath = Path.GetFullPath(args[1]);
        JsonNode manifest = JsonNode.Parse(File.ReadAllText(manifestPath)) ?? throw new InvalidDataException(manifestPath);
        JsonNode workshop = manifest["workshop"] ?? throw new InvalidDataException("manifest.json に workshop がありません");
        var id = new PublishedFileId_t(ulong.Parse(workshop["publishedFileId"]!.GetValue<string>()));
        JsonObject languages = workshop["languages"]!.AsObject();

        // steam_appid.txt を置く代わりに、環境変数でゲームの App ID を渡す。
        Environment.SetEnvironmentVariable("SteamAppId", AppId);
        Environment.SetEnvironmentVariable("SteamGameId", AppId);
        if (!SteamAPI.Init())
        {
            Console.Error.WriteLine("Steam に接続できませんでした。Steam を起動し、作品を公開したアカウントでログインしてください。");
            return 1;
        }
        try
        {
            foreach ((string name, JsonNode? node) in languages.ToList())
            {
                if (args[0] == "pull")
                {
                    (string title, string description) = Pull(id, name);
                    languages[name] = new JsonObject
                    {
                        ["title"] = title,
                        ["description"] = new JsonArray(description.Split('\n').Select(line => (JsonNode?)line).ToArray()),
                    };
                    Console.WriteLine(name + ": 題名「" + title + "」と説明を読み込みました");
                }
                else
                {
                    Push(id, name, node!["title"]!.GetValue<string>(), ReadDescription(node["description"]!));
                    Console.WriteLine(name + ": 題名と説明を送りました");
                }
            }
            if (args[0] == "pull")
            {
                var options = new JsonSerializerOptions
                {
                    WriteIndented = true,
                    IndentSize = 2,
                    NewLine = "\n",
                    Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
                };
                File.WriteAllText(manifestPath, manifest.ToJsonString(options) + "\n", new UTF8Encoding(false));
                Console.WriteLine(manifestPath + " に書き出しました");
            }
            return 0;
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine(ex.Message);
            return 1;
        }
        finally
        {
            SteamAPI.Shutdown();
        }
    }

    // 説明は、読みやすさのために 1 行ずつの配列で書く。文字列 1 つでもよい。
    private static string ReadDescription(JsonNode node)
    {
        string text = node is JsonArray lines
            ? string.Join("\n", lines.Select(line => line!.GetValue<string>()))
            : node.GetValue<string>();
        return text.Replace("\r\n", "\n").TrimEnd('\n');
    }

    private static (string Title, string Description) Pull(PublishedFileId_t id, string language)
    {
        UGCQueryHandle_t query = SteamUGC.CreateQueryUGCDetailsRequest(new[] { id }, 1);
        try
        {
            SteamUGC.SetLanguage(query, language);
            SteamUGC.SetReturnLongDescription(query, true);
            SteamUGCQueryCompleted_t result = Wait<SteamUGCQueryCompleted_t>(SteamUGC.SendQueryUGCRequest(query));
            if (result.m_eResult != EResult.k_EResultOK || result.m_unNumResultsReturned < 1
                || !SteamUGC.GetQueryUGCResult(query, 0, out SteamUGCDetails_t details)
                || details.m_eResult != EResult.k_EResultOK)
            {
                throw new IOException(language + ": 作品の情報を読めませんでした（" + result.m_eResult + "）");
            }
            return (details.m_rgchTitle, details.m_rgchDescription.Replace("\r\n", "\n").TrimEnd('\n'));
        }
        finally
        {
            SteamUGC.ReleaseQueryUGCRequest(query);
        }
    }

    private static void Push(PublishedFileId_t id, string language, string title, string description)
    {
        // ゲームの公開処理と同じ上限（UTF-8 で題名 129 バイト未満、説明 8000 バイト未満）。
        if (string.IsNullOrWhiteSpace(title) || Encoding.UTF8.GetByteCount(title) >= 129
            || Encoding.UTF8.GetByteCount(description) >= 8000)
        {
            throw new ArgumentException(language + ": 題名か説明が長すぎるか、題名が空です");
        }
        UGCUpdateHandle_t update = SteamUGC.StartItemUpdate(new AppId_t(uint.Parse(AppId)), id);
        if (!SteamUGC.SetItemUpdateLanguage(update, language)
            || !SteamUGC.SetItemTitle(update, title)
            || !SteamUGC.SetItemDescription(update, description))
        {
            throw new IOException(language + ": 更新の内容を設定できませんでした");
        }
        SubmitItemUpdateResult_t result = Wait<SubmitItemUpdateResult_t>(SteamUGC.SubmitItemUpdate(update, null));
        if (result.m_eResult != EResult.k_EResultOK)
        {
            throw new IOException(language + ": 送れませんでした（" + result.m_eResult + "）");
        }
    }

    private static T Wait<T>(SteamAPICall_t call) where T : struct
    {
        if (call == SteamAPICall_t.Invalid)
        {
            throw new IOException("Steam に要求を送れませんでした");
        }
        T? value = null;
        bool failed = false;
        using CallResult<T> callResult = CallResult<T>.Create((result, ioFailure) =>
        {
            value = result;
            failed = ioFailure;
        });
        callResult.Set(call);
        DateTime limit = DateTime.UtcNow + Timeout;
        while (value == null)
        {
            if (DateTime.UtcNow > limit)
            {
                throw new TimeoutException("Steam から応答がありませんでした");
            }
            SteamAPI.RunCallbacks();
            Thread.Sleep(50);
        }
        if (failed)
        {
            throw new IOException("Steam との通信に失敗しました");
        }
        return value.Value;
    }
}
