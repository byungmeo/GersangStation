using GersangStation.Modules;
using MaterialSkin.Controls;
using System.ComponentModel;
using System.Diagnostics;
using System.IO.Compression;
using System.Net;
using System.Text;
using static GersangStation.Form1;

namespace GersangStation;
public partial class Form_Patcher : MaterialForm {
    private const int NUM_RETRY = 15; // 모든 파일 다운로드 실패 시 다운로드 재시도 최대 횟수

    private string path_main;
    private string path_client_2;
    private string path_client_3;
    private string url_info;
    private string url_patch;
    private string url_vsn;
    private string version_current;
    private string version_latest;

    private Server server;
    private string serverName;

    private readonly object listLock = new object();
    Dictionary<string, string> list_retry = new Dictionary<string, string>();
    private bool patchSucceeded;
    private string patchFailureMessage = string.Empty;

    private BackgroundWorker worker = new BackgroundWorker();

    private string Opt => (server == Server.Main) ? "" : (server == Server.Test) ? "test_" : "rnd_";

    internal static void Open(Form owner, Server server, int? latest = null) {
        string key = GameMonitor.PathKey(server);
        int? current = VersionChecker.LowestPatchVersion(ConfigManager.GetConfig(key + 1),
            ConfigManager.GetConfig(key + 2), ConfigManager.GetConfig(key + 3));
        if (current == null) {
            CenteredMessageBox.Show(owner, "버전이 30000 이상인 클라이언트를 찾지 못했습니다. 설치 경로와 버전 파일을 확인해주세요.",
                "패치 불가", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }
        using var patcher = new Form_Patcher(server, current.Value, latest);
        if (!patcher.IsDisposed) ModalOverlay.ShowDialog(owner, patcher);
    }

    private Form_Patcher(Server server, int current, int? latest) {
        InitializeComponent();

        // .NET에서 지원하는 인코딩 공급자를 가져와서 등록 (없으면 euc-kr을 못불러와서 패치 파일 목록 받아올 때 한글이 깨짐)
        Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);

        this.server = server;
        serverName = (server == Server.Main) ? "Gersang_Server" : (server == Server.Test) ? "Test_Server" : "RnD_Server";
        url_info = $@"https://akgersang.xdn.kinxcdn.com/Gersang/Patch/{serverName}/Client_info_File/"; // + 버전(1001, 32006... etc)
        url_patch = $@"https://akgersang.xdn.kinxcdn.com/Gersang/Patch/{serverName}/Client_Patch_File/"; // + "{경로}/{파일명.확장자}"
        url_vsn = $@"https://akgersang.xdn.kinxcdn.com/Gersang/Patch/{serverName}/Client_Patch_File/Online/vsn.dat.gsz";

        path_main = ConfigManager.GetConfig($"client_path_{Opt}1");
        path_client_2 = ConfigManager.GetConfig($"client_path_{Opt}2");
        path_client_3 = ConfigManager.GetConfig($"client_path_{Opt}3");

        version_current = current.ToString();
        version_latest = latest?.ToString() ?? VersionChecker.GetLatestVersion(this, url_vsn);
        if(version_current == "" || version_latest == "") {
            this.Close();
            return;
        }
    }

    private void Form_Patcher_v2_Load(object sender, EventArgs e) {
        textBox_currentVersion.Text = version_current;
        textBox_latestVersion.Text = version_latest;

        if(path_client_2 == "" && path_client_3 == "") {
            materialCheckbox_apply.Checked = false;
            materialCheckbox_apply.Enabled = false;
            toolTip1.Active = true;
            toolTip1.SetToolTip(materialCheckbox_apply, "다클라 경로가 설정되어있지 않아 비활성화 되었습니다.");
        }
    }

    private void materialButton_startPatch_Click(object sender, EventArgs e) {
        // 현재 버전을 조작한 경우
        if(version_current != textBox_currentVersion.Text) {
            string text = textBox_currentVersion.Text;
            // 비어있으면 안되며, 숫자 형식이어야 하고, 반드시 5자여야 한다
            if(text == "" || false == int.TryParse(text, out int result) || text.Length != 5) {
                CenteredMessageBox.Show(this, "현재 버전을 확인해주세요.\n버전은 5자리 숫자로 이루어져 있습니다.", "현재 버전 확인", MessageBoxButtons.OK, MessageBoxIcon.Error);
                return;
            }
            version_current = textBox_currentVersion.Text;
        }

        if(false == ClientCreator.IsValidPath(this, path_main, true, server)) {
            return;
        }

        if(path_client_2 != "") {
            bool isValid = ClientCreator.IsValidPath(this, path_client_2, false, server);
            if(!isValid)
                return;
        }

        if(path_client_3 != "") {
            bool isValid = ClientCreator.IsValidPath(this, path_client_3, false, server);
            if(!isValid)
                return;
        }

        // 다클라 버전을 기준으로 패치해도 본클라에는 항상 파일을 적용합니다.
        string mainVersion = VersionChecker.GetCurrentVersion(this, path_main);
        if (mainVersion.Length == 0) return;
        if (ClientCreator.RequiresReinstallForPatch(version_current, version_latest) ||
            ClientCreator.RequiresReinstallForPatch(mainVersion, version_latest)) {
            ClientCreator.ShowReinstallRequiredDialog(this,
                $"현재 설치된 거상 클라이언트 버전이 v{ClientCreator.ReinstallRequiredBoundaryVersion} 미만이고,"
                + $"\n최신 버전은 v{ClientCreator.ReinstallRequiredBoundaryVersion} 이상입니다."
                + "\n이 구간은 기존 패치 방식이 더 이상 지원되지 않습니다."
                + "\n게임을 재설치한 뒤 다시 진행해주세요.",
                "재설치 필요 안내");
            return;
        }

        int equal = 1;
        if(version_current == version_latest) {
            DialogResult dr = CenteredMessageBox.Show(this, "현재 버전과 최신 버전이 같습니다.\n그래도 패치 하시겠습니까?", "버전 같음", MessageBoxButtons.YesNo, MessageBoxIcon.Information);
            if(dr == DialogResult.No) {
                this.DialogResult = DialogResult.OK;
                return;
            } else {
                equal = 0;
            }
        }

        ////////////////////////////////////////////////////////////////////////////////////////////////////////////

        worker.DoWork += new DoWorkEventHandler((object? sender, DoWorkEventArgs e) => StartPatch(equal));
        worker.RunWorkerCompleted += Worker_RunWorkerCompleted;
        worker.ProgressChanged += ProgressChanged;
        patchSucceeded = true;
        patchFailureMessage = string.Empty;
        materialButton_startPatch.Enabled = false;
        materialButton_startPatch.Text = "패치 진행중...";
        worker.RunWorkerAsync();
    }

    private void ProgressChanged(object? sender, ProgressChangedEventArgs e) {
        if(this.InvokeRequired) {
            materialButton_startPatch.Invoke((Action)(() => materialButton_startPatch.Text = e.UserState.ToString()));
            progressBar.Invoke((Action)(() => progressBar.Value = e.ProgressPercentage));
        } else {
            materialButton_startPatch.Text = e.UserState.ToString();
            progressBar.Value = e.ProgressPercentage;
        }
    }

    private void Worker_RunWorkerCompleted(object? sender, RunWorkerCompletedEventArgs e) {
        if(patchSucceeded) {
            materialButton_startPatch.Text = "패치 완료";
            CenteredMessageBox.Show(this, "패치가 모두 완료되었습니다.", "패치 완료", MessageBoxButtons.OK, MessageBoxIcon.Information);
            this.DialogResult = DialogResult.OK;
            return;
        }

        materialButton_startPatch.Text = "패치 실패";
        if(!string.IsNullOrWhiteSpace(patchFailureMessage)) {
            CenteredMessageBox.Show(this, patchFailureMessage, "패치 실패", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
    }

    public void StartPatch(int equal) {
        // ProgressChanged(this, new ProgressChangedEventArgs(currProgress, $"클라이언트의 파일을 읽어오는 중 입니다.  ({currCount} / {tasks.Count})")
        Logger.Info(LogArea.Patch, "패치 시작");
        DirectoryInfo directory_patch = new DirectoryInfo(Application.StartupPath + @"\patch");
        if(!directory_patch.Exists) { directory_patch.Create(); }

        DirectoryInfo directory_info = new DirectoryInfo(directory_patch + @"\info");
        if(!directory_info.Exists) { directory_info.Create(); }

        DirectoryInfo directory_file = new DirectoryInfo(directory_patch + @"\" + server + "_" + version_current + "-" + version_latest);
        if(!directory_file.Exists) { directory_file.Create(); }

        Dictionary<string, string> list_patchFile; //key값으로 다운로드주소, value값으로 경로및파일명 저장

        Logger.Info(LogArea.Patch, "패치 정보 파일 목록 추출 및 병합 시작");
        ProgressChanged(this, new ProgressChangedEventArgs(0, "패치 파일 목록 추출 중..."));
        list_patchFile = GetPatchFileList(equal, directory_info, directory_file);

        Logger.Info(LogArea.Patch, "패치 파일 다운로드 시작");
        ProgressChanged(this, new ProgressChangedEventArgs(10, $"다운로드 중... (파일 개수 : {list_patchFile.Count})"));
        bool isSuccess = DownloadAll(list_patchFile);
        if(!isSuccess) {
            Logger.Error(LogArea.Patch, "패치 파일 다운로드 실패로 패치 종료");
            patchSucceeded = false;
            patchFailureMessage = "패치 파일 다운로드에 실패하였습니다.\n문의 또는 로그를 확인 바랍니다.";
            ProgressChanged(this, new ProgressChangedEventArgs(100, $"패치 실패"));
            return; // 다운로드 실패 시 패치 적용하지 않음.
        }

        Logger.Info(LogArea.Patch, "압축 해제 및 패치 파일 적용 시작");
        ProgressChanged(this, new ProgressChangedEventArgs(60, $"압축 해제 중..."));
        ExtractAll(directory_file.FullName, materialCheckbox_apply.Checked);

        //다클라 패치 적용
        bool useSymbolic = bool.Parse(ConfigManager.GetConfig("use_symbolic"));
        if(materialCheckbox_apply.Checked && useSymbolic) {
            Logger.Info(LogArea.Patch, "다클라 패치 시작");
            ProgressChanged(this, new ProgressChangedEventArgs(80, $"다클라 패치 적용 중..."));
            bool created = ClientCreator.CreateClient(this, path_main, path_client_2, path_client_3, server);
            if(!created) {
                Logger.Error(LogArea.Patch, "다클라 패치 적용 실패");
                patchSucceeded = false;
                patchFailureMessage = "메인 클라이언트 패치는 완료되었지만 다클라 재구성에 실패했습니다.";
                ProgressChanged(this, new ProgressChangedEventArgs(100, $"다클라 재구성 실패"));
                return;
            }
        }

        //패치 후 파일 삭제
        if(materialCheckbox_delete.Checked) {
            Logger.Info(LogArea.Patch, "패치 파일 삭제 시작");
            ProgressChanged(this, new ProgressChangedEventArgs(90, $"패치 후 파일 삭제 중..."));
            try {
                directory_file.Delete(true);
            } catch(Exception ex) {
                Logger.Warn(LogArea.Patch, "패치 파일 폴더 삭제 실패", ex);
            }
        }

        Logger.Info(LogArea.Patch, "패치 종료");
        ProgressChanged(this, new ProgressChangedEventArgs(100, $"패치 완료!"));
    }

    public Dictionary<string, string> GetPatchFileList(int equal, DirectoryInfo directory_info, DirectoryInfo directory_file) {
        List<string> list_infoFile = new List<string>();

        using(var webClient = new WebClient()) {
            for(int i = Int32.Parse(version_current) + equal; i <= Int32.Parse(version_latest); i++) {
                string url = url_info + i;
                try {
                    webClient.DownloadFile(new Uri(url), directory_info + @"\" + server + "_" + i + ".txt");
                    Trace.WriteLine(i + " 버전 패치정보 파일 다운로드 성공\n");
                    list_infoFile.Add(i.ToString());
                } catch(Exception ex) {
                    //다운로드 실패 시 다음 버전으로 넘어갑니다
                    Trace.WriteLine("버전 " + i + " 이 존재하지 않아 다음 버전으로 넘어갑니다.\n");
                    Trace.WriteLine(ex.Message);
                }
            }
            Logger.Info(LogArea.Patch, "모든 패치 정보 파일 다운로드 완료"); ////////////////////////////////////////////////////////////////////////////////--

            Dictionary<string, string> list_patchFile = new Dictionary<string, string>(); //key값으로 다운로드주소, value값으로 경로및파일명 저장

            //몇번의 패치가 존재하든, 한꺼번에 패치하기위해 여러 패치정보파일에서 중복없이 파일 리스트를 뽑아옵니다.
            Stream FS = new FileStream(directory_info + @"\" + server + "_" + version_current + "-" + version_latest + ".txt", FileMode.Create, FileAccess.Write);
            using(var wr = new StreamWriter(FS, Encoding.GetEncoding("euc-kr"))) { //디버깅용으로 새로운 정보 파일을 생성합니다.
                wr.WriteLine("파일명\t다운로드주소\t경로"); //디버깅용
                foreach(string item in list_infoFile) {
                    string[] lines = File.ReadAllLines(directory_info + @"\" + server + "_" + item + ".txt", Encoding.GetEncoding("euc-kr")); //패치정보파일에서 모든 텍스트를 읽어옵니다.

                    //패치정보파일의 첫 4줄은 쓸모없으므로 생략하고, 5번째 줄부터 읽습니다.
                    for(int i = 4; i < lines.Length; i++) {
                        string[] row = lines[i].Split('\t'); //한 줄을 탭을 간격으로 나눕니다. (디버깅용)

                        //만약 EOF가 등장했다면 루프를 빠져나갑니다.
                        if(row[0] == ";EOF") {
                            break;
                        }

                        //row[1] == 파일명
                        //row[3] == 내부경로
                        string file_name = row[1];
                        string file_inner_path = row[3];
                        string file_download_address = url_patch + file_inner_path + file_name;
                        string file_full_path = directory_file.FullName + @"\" + file_inner_path + file_name;

                        if(!list_patchFile.ContainsKey(file_download_address)) {
                            //내부 폴더 생성
                            DirectoryInfo fileInnerDirectory = new DirectoryInfo(new FileInfo(file_full_path).DirectoryName);
                            if(!fileInnerDirectory.Exists) { fileInnerDirectory.Create(); }

                            if(File.Exists(file_full_path))
                                Trace.WriteLine(file_name + " 는 이미 존재합니다!");
                            else
                                list_patchFile.Add(file_download_address, file_full_path);

                            wr.WriteLine(file_name + "\t" + file_download_address + "\t" + file_full_path); //디버깅용
                        }
                    }
                }
            }

            return list_patchFile;
        }
    }

    public void ExtractAll(string patch_dir, bool withClients) {
        foreach(string file in Directory.EnumerateFiles(patch_dir, "*.*", SearchOption.AllDirectories)) {
            string dest1 = path_main + file.Remove(0, patch_dir.Length);
            dest1 = dest1.Remove(dest1.LastIndexOf('\\'));
            Trace.WriteLine(file + " -> " + dest1);
            try {
                ZipFile.ExtractToDirectory(file, dest1, true);
            } catch(Exception ex) {
                Logger.Error(LogArea.Patch, $"패치 파일 압축 해제 실패 ({file})", ex);
            }

            bool useSymbolic = bool.Parse(ConfigManager.GetConfig("use_symbolic"));
            if(!useSymbolic && withClients) {
                if(path_client_2 != "") {
                    string dest2 = path_client_2 + file.Remove(0, patch_dir.Length);
                    dest2 = dest2.Remove(dest2.LastIndexOf('\\'));
                    Trace.WriteLine(file + " -> " + dest2);
                    try {
                        ZipFile.ExtractToDirectory(file, dest2, true);
                    } catch(Exception ex) {
                        Logger.Error(LogArea.Patch, $"패치 파일 압축 해제 실패 ({file})", ex);
                    }
                }

                if(path_client_3 != "") {
                    string dest3 = path_client_3 + file.Remove(0, patch_dir.Length);
                    dest3 = dest3.Remove(dest3.LastIndexOf('\\'));
                    Trace.WriteLine(file + " -> " + dest3);
                    try {
                        ZipFile.ExtractToDirectory(file, dest3, true);
                    } catch(Exception ex) {
                        Logger.Error(LogArea.Patch, $"패치 파일 압축 해제 실패 ({file})", ex);
                    }
                }
            }
        }
    }

    public bool DownloadAll(Dictionary<string, string> list) {
        // 리스트의 모든 파일을 다운로드
        Parallel.ForEach(
            list,
            new ParallelOptions { MaxDegreeOfParallelism = 10 },
            DownloadFile);

        // 아직도 모든 파일을 다운로드 하지 못한 경우
        if(list_retry.Count > 0) {
            foreach(var item in list_retry) {
                Logger.Warn(LogArea.Patch, $"다운로드 실패 주소 ({item.Key})");
            }

            Logger.Info(LogArea.Patch, "다운로드 실패 파일 재시도 시작");

            // NUM_RETRY 만큼 다운로드 재시도
            for(int i = 0; i < NUM_RETRY; i++) {
                if(list_retry.Count == 0) {
                    break;
                }

                Logger.Info(LogArea.Patch, $"재다운로드 {i + 1}회 차 (총 {list_retry.Count}개)");

                Parallel.ForEach(
                list_retry,
                new ParallelOptions { MaxDegreeOfParallelism = 10 },
                RetryDownloadFile);
            }

            // 그럼에도 실패
            if(list_retry.Count > 0) {
                Logger.Error(LogArea.Patch, $"재다운로드 {NUM_RETRY}회 시도 후 실패");
                foreach(var item in list_retry) {
                    Logger.Error(LogArea.Patch, $"최종 다운로드 실패 주소 ({item.Key})");
                }

                list_retry.Clear();
                return false;
            } else {
                Logger.Info(LogArea.Patch, "모든 파일 다운로드 완료");
            }
        } else {
            Logger.Info(LogArea.Patch, "모든 파일 다운로드 완료");
        }

        list_retry.Clear();
        return true;
    }

    public void DownloadFile(KeyValuePair<string, string> item) {
        using(var client = new WebClient()) {
            client.Headers.Add("User-Agent", "Mozilla/4.0 (compatible; MSIE 8.0)");

            string file_name = item.Value.Substring(item.Value.LastIndexOf('\\') + 1);

            //내부 폴더 생성
            DirectoryInfo fileInnerDirectory = new DirectoryInfo(new FileInfo(item.Value).DirectoryName);
            if(!fileInnerDirectory.Exists) { fileInnerDirectory.Create(); }

            Trace.WriteLine($"[다운로드 시작] {file_name}");

            try {
                client.DownloadFile(item.Key, item.Value);
                Trace.WriteLine($"[다운로드 성공] {file_name}");
            } catch(WebException e) {
                Logger.Warn(LogArea.Patch, $"파일 다운로드 실패 ({file_name})", e);
                lock(listLock) {
                    list_retry.Add(item.Key, item.Value);
                }
            }
        }
    }

    public void RetryDownloadFile(KeyValuePair<string, string> item) {
        using(var client = new WebClient()) {
            client.Headers.Add("User-Agent", "Mozilla/4.0 (compatible; MSIE 8.0)");

            string file_name = item.Value.Substring(item.Value.LastIndexOf('\\') + 1);

            //내부 폴더 생성
            DirectoryInfo fileInnerDirectory = new(path: new FileInfo(item.Value).DirectoryName);
            if(!fileInnerDirectory.Exists) { fileInnerDirectory.Create(); }

            Trace.WriteLine($"[재다운로드 시작] {file_name}");

            try {
                client.DownloadFile(item.Key, item.Value);
                Trace.WriteLine($"[재다운로드 성공] {file_name}");
                lock(listLock) {
                    list_retry.Remove(item.Key);
                }
            } catch(WebException e) {
                Logger.Warn(LogArea.Patch, $"파일 재다운로드 실패 ({file_name})", e);
            }
        }
    }

    private void Form_Patcher_FormClosing(object sender, FormClosingEventArgs e) {
        if(worker.IsBusy) {
            DialogResult dr = CenteredMessageBox.Show(this, "패치 중에는 중단할 수 없습니다.", "중단 불가", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            e.Cancel = true;
        }
    }

    private void linkLabel_qa_LinkClicked(object sender, LinkLabelLinkClickedEventArgs e) {
        Process.Start(new ProcessStartInfo("https://github.com/byungmeo/GersangStation/discussions/73") { UseShellExecute = true });
    }
}
