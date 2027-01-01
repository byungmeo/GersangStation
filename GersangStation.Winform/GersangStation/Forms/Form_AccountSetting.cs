using GersangStation.Modules;
using MaterialSkin.Controls;
using System.Diagnostics;
using System.Security.Cryptography;

namespace GersangStation;

public partial class Form_AccountSetting : MaterialForm {
    public Form_AccountSetting() {
        InitializeComponent();
    }

    private void Form_AccountSetting_Load(object sender, EventArgs e) {
        LoadListBox();
    }

    private void materialButton_close_Click(object sender, EventArgs e) {
        this.DialogResult = DialogResult.OK;
    }

    private static void ConvertFullWidthAscii(MaterialTextBox2 input) {
        string text = input.Text;
        if (!text.AsSpan().ContainsAnyInRange('\uFF01', '\uFF5E')) return;

        int start = input.SelectionStart;
        int length = input.SelectionLength;
        input.Text = string.Create(text.Length, text, static (result, source) => {
            for (int i = 0; i < source.Length; i++) {
                char c = source[i];
                result[i] = c is >= '\uFF01' and <= '\uFF5E' ? (char)(c - 0xFEE0) : c;
            }
        });
        input.SelectionStart = start;
        input.SelectionLength = length;
    }

    private void materialButton_addAccount_Click(object sender, EventArgs e) {
        SavedAccount? original = sender == materialButton_changeAccount ? SelectedAccount : null;
        if (sender == materialButton_changeAccount && original == null) return;

        //계정 추가 대화상자용 폼
        using MaterialForm dialog_addAccount = new() {
            FormStyle = FormStyles.ActionBar_None,
            Sizable = false,
            StartPosition = FormStartPosition.CenterParent,
            Size = new Size(240, 268),
            MaximizeBox = false,
            MinimizeBox = false,
            ShowInTaskbar = false,
            ImeMode = ImeMode.NoControl // 전각 반각 오류 방지
        };

        //id 입력 텍스트박스
        MaterialTextBox2 textBox_id = new MaterialTextBox2() {
            Hint = "ID 입력",
            Size = new Size(206, 48),
            Location = new Point(17, 40),
            ImeMode = ImeMode.Disable
        };
        dialog_addAccount.Controls.Add(textBox_id);

        //패스워드 입력 텍스트박스
        MaterialTextBox2 textBox_pw = new MaterialTextBox2() {
            Hint = "패스워드 입력",
            Size = new Size(206, 48),
            Location = new Point(17, 100),
            UseSystemPasswordChar = true,
            PasswordChar = '●',
            ImeMode = ImeMode.Disable
        };
        dialog_addAccount.Controls.Add(textBox_pw);

        // 편집 시 기존 계정 정보를 불러온 뒤부터 입력값을 변환합니다.
        dialog_addAccount.Shown += (_, _) => {
            textBox_id.TextChanged += (_, _) => ConvertFullWidthAscii(textBox_id);
            textBox_pw.TextChanged += (_, _) => ConvertFullWidthAscii(textBox_pw);
        };

        //별명 입력
        MaterialTextBox2 textBox_nickname = new MaterialTextBox2() {
            Hint = "별명 입력 (선택사항)",
            Size = new Size(162, 48),
            Location = new Point(17, 160),
            Enabled = false,
            ImeMode = ImeMode.NoControl // 전각 반각 오류 방지
        };
        dialog_addAccount.Controls.Add(textBox_nickname);

        MaterialCheckbox checkBox_useNickname = new MaterialCheckbox() {
            Text = "",
            Checked = false,
            Location = new Point(184, 166),
            TabStop = false,
            ImeMode = ImeMode.NoControl // 전각 반각 오류 방지
        };
        checkBox_useNickname.CheckedChanged += (sender, e) => {
            if (true == checkBox_useNickname.Checked) {
                textBox_nickname.Enabled = true;
            } else {
                textBox_nickname.Enabled = false;
                textBox_nickname.Text = textBox_id.Text;
            }
        };
        textBox_id.TextChanged += (sender, e) => {
            if (false == checkBox_useNickname.Checked) {
                textBox_nickname.Text = textBox_id.Text;
            }
        };
        dialog_addAccount.Controls.Add(checkBox_useNickname);

        //계정 추가 버튼
        MaterialButton button_confirm = new MaterialButton() {
            Text = original == null ? "추가" : "수정",
            AutoSize = false,
            Size = new Size(64, 36),
            Location = new Point(88, 219),
            ImeMode = ImeMode.NoControl // 전각 반각 오류 방지
        };
        
        dialog_addAccount.Controls.Add(button_confirm);
        dialog_addAccount.AcceptButton = button_confirm; //엔터 버튼을 누르면 이 버튼을 클릭합니다.

        string? originalPassword = null;
        if (original != null) {
            try {
                originalPassword = EncryptionSupporter.Unprotect(original.Password);
            } catch (CryptographicException) {
                CenteredMessageBox.Show(this, "저장된 비밀번호를 복호화할 수 없습니다.", "계정 수정");
                return;
            }
            if (originalPassword == "") {
                CenteredMessageBox.Show(this, "저장된 비밀번호를 읽을 수 없어 수정할 수 없습니다.", "계정 수정");
                return;
            }
            checkBox_useNickname.Checked = original.DisplayName != original.Id;
            textBox_id.Text = original.Id;
            textBox_pw.Text = originalPassword;
            textBox_nickname.Text = original.DisplayName;
        }

        button_confirm.Click += (_, _) => {
            string id = textBox_id.Text;
            string password = textBox_pw.Text;
            string nickname = textBox_nickname.Text;
            if (original != null && password != originalPassword && password.Contains(' ')) {
                CenteredMessageBox.Show(dialog_addAccount, "패스워드에 공백이 포함되어 있습니다.\n다시 입력 해주세요.");
                return;
            }

            if (TrySave(dialog_addAccount, () => {
                if (original == null) ConfigManager.AddAccount(id, password, nickname);
                else ConfigManager.UpdateAccount(original, id, password == originalPassword ? null : password, nickname);
            })) dialog_addAccount.DialogResult = DialogResult.OK;
        };

        if (ModalOverlay.ShowDialog(this, dialog_addAccount) == DialogResult.OK) LoadListBox();
    }

    private List<SavedAccount> accounts = [];
    private SavedAccount? SelectedAccount => accounts.ElementAtOrDefault(materialListBox1.SelectedIndex);

    private void materialButton_removeAccount_Click(object sender, EventArgs e) {
        if (SelectedAccount is not { } account) return;
        if (CenteredMessageBox.Show(this, "정말로 삭제하시겠습니까?", "계정 삭제", MessageBoxButtons.YesNo,
            MessageBoxIcon.Warning) != DialogResult.Yes) return;
        if (TrySave(this, () => ConfigManager.RemoveAccount(account))) LoadListBox();
    }

    private static bool TrySave(Form owner, Action save) {
        try {
            save();
            return true;
        } catch (InvalidDataException ex) {
            CenteredMessageBox.Show(owner, ex.Message, "계정 설정", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        } catch (Exception ex) when (ex is System.Configuration.ConfigurationErrorsException or
            IOException or UnauthorizedAccessException or CryptographicException or ArgumentException) {
            CenteredMessageBox.Show(owner, "계정 설정을 저장할 수 없습니다. 설정 파일과 쓰기 권한을 확인해주세요.",
                "계정 설정", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
        return false;
    }

    private void MoveAccount_Click(object sender, EventArgs e) {
        if (SelectedAccount is not { } account) return;
        int offset = sender == moveUp ? -1 : 1;
        if (TrySave(this, () => ConfigManager.MoveAccount(account, offset))) LoadListBox(account.Key);
    }

    private void UpdateMoveButtons() {
        int index = materialListBox1.SelectedIndex;
        moveUp.Enabled = index > 0;
        moveDown.Enabled = index >= 0 && index < accounts.Count - 1;
    }

    private void LoadListBox(Guid? select = null) {
        accounts = ConfigManager.GetAccounts().Items;
        materialListBox1.Clear();
        foreach (var account in accounts) materialListBox1.AddItem(account.ToString());
        if (select != null) {
            int index = accounts.FindIndex(a => a.Key == select);
            materialListBox1.SelectedIndex = index;
            var scroll = materialListBox1.Controls.OfType<MaterialScrollBar>().FirstOrDefault();
            if (scroll != null && scroll.Visible && index >= 0) {
                int bottom = (index + 1) * scroll.Maximum / accounts.Count;
                scroll.Value = Math.Max(0, bottom - materialListBox1.Height);
            }
        }
        UpdateMoveButtons();
    }

    private void linkLabel1_LinkClicked(object sender, LinkLabelLinkClickedEventArgs e) {
        Process.Start(new ProcessStartInfo("https://blog.naver.com/kog5071/222650978419") { UseShellExecute = true });
    }
}
