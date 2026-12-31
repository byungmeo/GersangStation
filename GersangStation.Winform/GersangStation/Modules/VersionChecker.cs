using System.Diagnostics;
using System.IO.Compression;
using System.Net;

namespace GersangStation.Modules;

internal class VersionChecker {
    private static int ReadVersion(string path) {
        using var reader = new BinaryReader(File.OpenRead(Path.Combine(path, "Online", "vsn.dat")));
        return ~reader.ReadInt32();
    }

    // Only the patch range is shared. Launch checks still use the selected installation.
    internal static int? LowestPatchVersion(params string[] paths) {
        int? lowest = null;
        foreach (var path in paths) {
            if (string.IsNullOrWhiteSpace(path)) continue;
            try {
                int version = ReadVersion(path);
                if (version >= 30000 && (lowest == null || version < lowest)) lowest = version;
            } catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException) {
                Trace.WriteLine($"Skipped patch version: {ex.GetType().Name}");
            }
        }
        return lowest;
    }

    public static string GetCurrentVersion(Form owner, string path_main) {
        try {
            return ReadVersion(path_main).ToString();
        } catch(Exception e) {
            CenteredMessageBox.Show(owner, "현재 거상 버전 확인 중 오류가 발생하였습니다.\n문의해주세요." + e.Message
                , "거상 경로 확인 실패", MessageBoxButtons.OK, MessageBoxIcon.Error);
            return "";
        }
    }

    /// <summary>
    /// 거상 최신 버전을 반환
    /// </summary>
    /// <param name="url_vsn"></param>
    /// <returns></returns>
    public static string GetLatestVersion(Form owner, string url_vsn) {
        try {
            Trace.WriteLine("vsn파일을 다운로드 합니다.");
            return CheckServerVsn(url_vsn);
        }
        catch(Exception e) {
            CenteredMessageBox.Show(owner, "거상 최신 버전 확인 중 오류가 발생하였습니다.\n문의해주세요.\n" + e.Message
                , "거상 경로 확인 실패", MessageBoxButtons.OK, MessageBoxIcon.Error);
            return "";
        }
    }

    private static readonly HttpClient Client = new() { Timeout = TimeSpan.FromSeconds(15) };

    public static async Task<int> GetLatestVersionAsync(string url, CancellationToken token) {
        byte[] data = await Client.GetByteArrayAsync(url, token);
        using var archive = new ZipArchive(new MemoryStream(data), ZipArchiveMode.Read);
        using var reader = new BinaryReader((archive.GetEntry("vsn.dat") ??
            throw new InvalidDataException("vsn.dat 파일이 없습니다.")).Open());
        int version = ~reader.ReadInt32();
        return version > 0 ? version : throw new InvalidDataException("올바른 거상 버전이 아닙니다.");
    }

    private static string CheckServerVsn(string url_vsn) {
        string version;
        DirectoryInfo binDirectory = new DirectoryInfo(Application.StartupPath + @"\bin");

        //현재 거상 최신 버전을 확인합니다
        using (WebClient client = new()) {
            ServicePointManager.Expect100Continue = true;
            ServicePointManager.ServerCertificateValidationCallback = delegate { return true; };

            //마이크로소프트 권장 사항 : 보안프로토콜의 결정은 운영체제에게 맡겨야 한다.
            //ServicePointManager.SecurityProtocol = SecurityProtocolType.Tls | SecurityProtocolType.Tls11 | SecurityProtocolType.Tls12 | SecurityProtocolType.Tls13;

            client.Headers.Add("User-Agent", "Mozilla/4.0 (compatible; MSIE 8.0)");

            if (!binDirectory.Exists) binDirectory.Create();
            else {
                foreach(FileInfo file in binDirectory.GetFiles()) {
                    if(file.Name.Equals("vsn.dat")) file.Delete();
                }
            }

            client.DownloadFile(new Uri(url_vsn), Application.StartupPath + @"\bin\vsn.dat.gsz");

            Trace.WriteLine("vsn.dat.gsz 파일 다운로드 완료");
            ZipFile.ExtractToDirectory(binDirectory.FullName + @"\vsn.dat.gsz", binDirectory.FullName);
            Trace.WriteLine("vsn.dat 파일 압축 해제 완료");
        }

        FileStream fs = File.OpenRead(binDirectory.FullName + @"\vsn.dat");
        BinaryReader br = new BinaryReader(fs);
        version = (-(br.ReadInt32() + 1)).ToString();
        Trace.WriteLine("서버에 게시된 거상 최신 버전 : " + version);
        fs.Close();
        br.Close();
        return version;
    }
}
