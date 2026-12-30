namespace GersangStation
{
    partial class Form1
    {
        /// <summary>
        ///  Required designer variable.
        /// </summary>
        private System.ComponentModel.IContainer components = null;

        /// <summary>
        ///  Clean up any resources being used.
        /// </summary>
        /// <param name="disposing">true if managed resources should be disposed; otherwise, false.</param>
        protected override void Dispose(bool disposing)
        {
            if (disposing && (components != null))
            {
                components.Dispose();
            }
            base.Dispose(disposing);
        }

        #region Windows Form Designer generated code

        /// <summary>
        ///  Required method for Designer support - do not modify
        ///  the contents of this method with the code editor.
        /// </summary>
        private void InitializeComponent() {
            components = new System.ComponentModel.Container();
            System.ComponentModel.ComponentResourceManager resources = new System.ComponentModel.ComponentResourceManager(typeof(Form1));
            materialTabControl1 = new MaterialSkin.Controls.MaterialTabControl();
            tabPage_home = new TabPage();
            comboBox_selectServer = new ComboBox();
            linkLabel_announcement = new LinkLabel();
            pictureBox2 = new PictureBox();
            button_start_3 = new LaunchButton();
            button_start_2 = new LaunchButton();
            materialButton_shortcut_1 = new MaterialSkin.Controls.MaterialButton();
            materialButton_shortcut_2 = new MaterialSkin.Controls.MaterialButton();
            materialButton_debugging = new MaterialSkin.Controls.MaterialButton();
            materialButton_shortcut_4 = new MaterialSkin.Controls.MaterialButton();
            button_browser_1 = new BrowserButton();
            materialButton_shortcut_3 = new MaterialSkin.Controls.MaterialButton();
            button_start_1 = new LaunchButton();
            button_browser_3 = new BrowserButton();
            materialComboBox_account_3 = new MaterialSkin.Controls.MaterialComboBox();
            button_browser_2 = new BrowserButton();
            materialComboBox_account_2 = new MaterialSkin.Controls.MaterialComboBox();
            materialComboBox_account_1 = new MaterialSkin.Controls.MaterialComboBox();
            radio_preset_4 = new MaterialSkin.Controls.MaterialRadioButton();
            radio_preset_3 = new MaterialSkin.Controls.MaterialRadioButton();
            radio_preset_2 = new MaterialSkin.Controls.MaterialRadioButton();
            radio_preset_1 = new MaterialSkin.Controls.MaterialRadioButton();
            tabPage_extension = new TabPage();
            tableLayoutPanel_extension = new TableLayoutPanel();
            tableLayoutPanel_extensionRows = new TableLayoutPanel();
            materialCheckbox_extension_mouseConfinement = new MaterialSkin.Controls.MaterialCheckbox();
            materialCheckbox_extension_windowSwitch = new MaterialSkin.Controls.MaterialCheckbox();
            materialCheckbox_extension_windowPlacement = new MaterialSkin.Controls.MaterialCheckbox();
            materialButton_extension_mouseConfinement = new MaterialSkin.Controls.MaterialButton();
            materialButton_extension_windowSwitch = new MaterialSkin.Controls.MaterialButton();
            materialButton_extension_windowPlacement = new MaterialSkin.Controls.MaterialButton();
            tabPage_settings = new TabPage();
            tableLayoutPanel_settings = new TableLayoutPanel();
            flowLayoutPanel_settings = new FlowLayoutPanel();
            materialButton_setting_startup = new MaterialSkin.Controls.MaterialButton();
            materialButton_setting_shortcut = new MaterialSkin.Controls.MaterialButton();
            materialButton_setting_client = new MaterialSkin.Controls.MaterialButton();
            materialButton_setting_account = new MaterialSkin.Controls.MaterialButton();
            tabPage_help = new TabPage();
            linkLabel1 = new LinkLabel();
            materialButton_blog = new MaterialSkin.Controls.MaterialButton();
            materialButton_gitHub = new MaterialSkin.Controls.MaterialButton();
            materialButton_license = new MaterialSkin.Controls.MaterialButton();
            materialButton_patchNote = new MaterialSkin.Controls.MaterialButton();
            label_version_latest = new MaterialSkin.Controls.MaterialLabel();
            label_version_current = new MaterialSkin.Controls.MaterialLabel();
            materialLabel1 = new MaterialSkin.Controls.MaterialLabel();
            pictureBox3 = new PictureBox();
            materialButton_question_kakao = new MaterialSkin.Controls.MaterialButton();
            tabPage_sponsor = new TabPage();
            materialLabel3 = new MaterialSkin.Controls.MaterialLabel();
            materialLabel2 = new MaterialSkin.Controls.MaterialLabel();
            materialButton_sponsor = new MaterialSkin.Controls.MaterialButton();
            materialListBox_sponsor = new MaterialSkin.Controls.MaterialListBox();
            menuIconList = new ImageList(components);
            folderBrowserDialog = new FolderBrowserDialog();
            toolTip1 = new ToolTip(components);
            button_tray = new Button();
            notifyIcon1 = new NotifyIcon(components);
            contextMenuStrip_tray = new ContextMenuStrip(components);
            toolStripMenuItem_open = new ToolStripMenuItem();
            toolStripSeparator1 = new ToolStripSeparator();
            toolStripMenuItem_client_1 = new ToolStripMenuItem();
            toolStripMenuItem_start_1 = new ToolStripMenuItem();
            toolStripMenuItem_client_2 = new ToolStripMenuItem();
            toolStripMenuItem_start_2 = new ToolStripMenuItem();
            toolStripMenuItem_client_3 = new ToolStripMenuItem();
            toolStripMenuItem_start_3 = new ToolStripMenuItem();
            toolStripSeparator2 = new ToolStripSeparator();
            toolStripMenuItem_exit = new ToolStripMenuItem();
            materialTabControl1.SuspendLayout();
            tabPage_home.SuspendLayout();
            ((System.ComponentModel.ISupportInitialize)pictureBox2).BeginInit();
            tabPage_extension.SuspendLayout();
            tableLayoutPanel_extension.SuspendLayout();
            tableLayoutPanel_extensionRows.SuspendLayout();
            tabPage_settings.SuspendLayout();
            tableLayoutPanel_settings.SuspendLayout();
            flowLayoutPanel_settings.SuspendLayout();
            tabPage_help.SuspendLayout();
            ((System.ComponentModel.ISupportInitialize)pictureBox3).BeginInit();
            tabPage_sponsor.SuspendLayout();
            contextMenuStrip_tray.SuspendLayout();
            SuspendLayout();
            // 
            // materialTabControl1
            // 
            materialTabControl1.Controls.Add(tabPage_home);
            materialTabControl1.Controls.Add(tabPage_extension);
            materialTabControl1.Controls.Add(tabPage_settings);
            materialTabControl1.Controls.Add(tabPage_help);
            materialTabControl1.Controls.Add(tabPage_sponsor);
            materialTabControl1.Depth = 0;
            materialTabControl1.Dock = DockStyle.Fill;
            materialTabControl1.ImageList = menuIconList;
            materialTabControl1.Location = new Point(3, 64);
            materialTabControl1.MouseState = MaterialSkin.MouseState.HOVER;
            materialTabControl1.Multiline = true;
            materialTabControl1.Name = "materialTabControl1";
            materialTabControl1.SelectedIndex = 0;
            materialTabControl1.Size = new Size(406, 253);
            materialTabControl1.TabIndex = 13;
            // 
            // tabPage_home
            // 
            tabPage_home.AutoScroll = true;
            tabPage_home.BackColor = Color.White;
            tabPage_home.Controls.Add(comboBox_selectServer);
            tabPage_home.Controls.Add(linkLabel_announcement);
            tabPage_home.Controls.Add(pictureBox2);
            tabPage_home.Controls.Add(button_start_3);
            tabPage_home.Controls.Add(button_start_2);
            tabPage_home.Controls.Add(materialButton_shortcut_1);
            tabPage_home.Controls.Add(materialButton_shortcut_2);
            tabPage_home.Controls.Add(materialButton_debugging);
            tabPage_home.Controls.Add(materialButton_shortcut_4);
            tabPage_home.Controls.Add(button_browser_1);
            tabPage_home.Controls.Add(materialButton_shortcut_3);
            tabPage_home.Controls.Add(button_start_1);
            tabPage_home.Controls.Add(button_browser_3);
            tabPage_home.Controls.Add(materialComboBox_account_3);
            tabPage_home.Controls.Add(button_browser_2);
            tabPage_home.Controls.Add(materialComboBox_account_2);
            tabPage_home.Controls.Add(materialComboBox_account_1);
            tabPage_home.Controls.Add(radio_preset_4);
            tabPage_home.Controls.Add(radio_preset_3);
            tabPage_home.Controls.Add(radio_preset_2);
            tabPage_home.Controls.Add(radio_preset_1);
            tabPage_home.ImageKey = "outline_home_black_24dp.png";
            tabPage_home.Location = new Point(4, 31);
            tabPage_home.Name = "tabPage_home";
            tabPage_home.Padding = new Padding(3);
            tabPage_home.Size = new Size(398, 218);
            tabPage_home.TabIndex = 0;
            tabPage_home.Text = "메인";
            // 
            // comboBox_selectServer
            // 
            comboBox_selectServer.DropDownStyle = ComboBoxStyle.DropDownList;
            comboBox_selectServer.Font = new Font("맑은 고딕", 11.25F, FontStyle.Regular, GraphicsUnit.Point);
            comboBox_selectServer.Items.AddRange(new object[] { "본섭", "테섭", "천라" });
            comboBox_selectServer.Location = new Point(212, 10);
            comboBox_selectServer.MaxDropDownItems = 3;
            comboBox_selectServer.Name = "comboBox_selectServer";
            comboBox_selectServer.Size = new Size(62, 28);
            comboBox_selectServer.TabIndex = 8;
            comboBox_selectServer.TabStop = false;
            comboBox_selectServer.SelectedIndexChanged += comboBox_selectServer_SelectedIndexChanged;
            // 
            // linkLabel_announcement
            // 
            linkLabel_announcement.AutoSize = true;
            linkLabel_announcement.Location = new Point(46, 224);
            linkLabel_announcement.Name = "linkLabel_announcement";
            linkLabel_announcement.Size = new Size(132, 15);
            linkLabel_announcement.TabIndex = 40;
            linkLabel_announcement.TabStop = false;
            linkLabel_announcement.Text = "공지사항 불러오는 중...";
            // 
            // pictureBox2
            // 
            pictureBox2.Image = (Image)resources.GetObject("pictureBox2.Image");
            pictureBox2.Location = new Point(18, 219);
            pictureBox2.Name = "pictureBox2";
            pictureBox2.Size = new Size(24, 24);
            pictureBox2.SizeMode = PictureBoxSizeMode.AutoSize;
            pictureBox2.TabIndex = 39;
            pictureBox2.TabStop = false;
            // 
            // button_start_3
            //
            button_start_3.AccessibleName = "3클라 게임 실행";
            button_start_3.AutoSize = false;
            button_start_3.AutoSizeMode = AutoSizeMode.GrowAndShrink;
            button_start_3.Density = MaterialSkin.Controls.MaterialButton.MaterialButtonDensity.Default;
            button_start_3.Depth = 0;
            button_start_3.HighEmphasis = false;
            button_start_3.Icon = (Image)resources.GetObject("materialButton_start_3.Icon");
            button_start_3.Margin = new Padding(4, 6, 4, 6);
            button_start_3.MouseState = MaterialSkin.MouseState.HOVER;
            button_start_3.NoAccentTextColor = Color.Empty;
            button_start_3.Type = MaterialSkin.Controls.MaterialButton.MaterialButtonType.Contained;
            button_start_3.UseAccentColor = false;
            button_start_3.UseVisualStyleBackColor = true;
            button_start_3.Location = new Point(288, 130);
            button_start_3.Name = "button_start_3";
            button_start_3.Size = new Size(44, 35);
            button_start_3.TabIndex = 26;
            button_start_3.TabStop = false;
            button_start_3.Click += AccountAction_Click;
            //
            // button_start_2
            //
            button_start_2.AccessibleName = "2클라 게임 실행";
            button_start_2.AutoSize = false;
            button_start_2.AutoSizeMode = AutoSizeMode.GrowAndShrink;
            button_start_2.Density = MaterialSkin.Controls.MaterialButton.MaterialButtonDensity.Default;
            button_start_2.Depth = 0;
            button_start_2.HighEmphasis = false;
            button_start_2.Icon = (Image)resources.GetObject("materialButton_start_2.Icon");
            button_start_2.Margin = new Padding(4, 6, 4, 6);
            button_start_2.MouseState = MaterialSkin.MouseState.HOVER;
            button_start_2.NoAccentTextColor = Color.Empty;
            button_start_2.Type = MaterialSkin.Controls.MaterialButton.MaterialButtonType.Contained;
            button_start_2.UseAccentColor = false;
            button_start_2.UseVisualStyleBackColor = true;
            button_start_2.Location = new Point(288, 89);
            button_start_2.Name = "button_start_2";
            button_start_2.Size = new Size(44, 35);
            button_start_2.TabIndex = 23;
            button_start_2.TabStop = false;
            button_start_2.Click += AccountAction_Click;
            //
            // materialButton_shortcut_1
            // 
            materialButton_shortcut_1.AutoSize = false;
            materialButton_shortcut_1.AutoSizeMode = AutoSizeMode.GrowAndShrink;
            materialButton_shortcut_1.Density = MaterialSkin.Controls.MaterialButton.MaterialButtonDensity.Default;
            materialButton_shortcut_1.Depth = 0;
            materialButton_shortcut_1.HighEmphasis = true;
            materialButton_shortcut_1.Icon = null;
            materialButton_shortcut_1.Location = new Point(18, 174);
            materialButton_shortcut_1.Margin = new Padding(4, 6, 4, 6);
            materialButton_shortcut_1.MouseState = MaterialSkin.MouseState.HOVER;
            materialButton_shortcut_1.Name = "materialButton_shortcut_1";
            materialButton_shortcut_1.NoAccentTextColor = Color.Empty;
            materialButton_shortcut_1.Size = new Size(73, 36);
            materialButton_shortcut_1.TabIndex = 27;
            materialButton_shortcut_1.TabStop = false;
            materialButton_shortcut_1.Text = "홈페이지1";
            materialButton_shortcut_1.Type = MaterialSkin.Controls.MaterialButton.MaterialButtonType.Contained;
            materialButton_shortcut_1.UseAccentColor = false;
            materialButton_shortcut_1.UseVisualStyleBackColor = true;
            materialButton_shortcut_1.Click += materialButton_shortcut_Click;
            // 
            // materialButton_shortcut_2
            // 
            materialButton_shortcut_2.AutoSize = false;
            materialButton_shortcut_2.AutoSizeMode = AutoSizeMode.GrowAndShrink;
            materialButton_shortcut_2.Density = MaterialSkin.Controls.MaterialButton.MaterialButtonDensity.Default;
            materialButton_shortcut_2.Depth = 0;
            materialButton_shortcut_2.HighEmphasis = true;
            materialButton_shortcut_2.Icon = null;
            materialButton_shortcut_2.Location = new Point(98, 174);
            materialButton_shortcut_2.Margin = new Padding(4, 6, 4, 6);
            materialButton_shortcut_2.MouseState = MaterialSkin.MouseState.HOVER;
            materialButton_shortcut_2.Name = "materialButton_shortcut_2";
            materialButton_shortcut_2.NoAccentTextColor = Color.Empty;
            materialButton_shortcut_2.Size = new Size(73, 36);
            materialButton_shortcut_2.TabIndex = 28;
            materialButton_shortcut_2.TabStop = false;
            materialButton_shortcut_2.Text = "홈페이지2";
            materialButton_shortcut_2.Type = MaterialSkin.Controls.MaterialButton.MaterialButtonType.Contained;
            materialButton_shortcut_2.UseAccentColor = false;
            materialButton_shortcut_2.UseVisualStyleBackColor = true;
            materialButton_shortcut_2.Click += materialButton_shortcut_Click;
            // 
            // materialButton_debugging
            // 
            materialButton_debugging.AutoSize = false;
            materialButton_debugging.AutoSizeMode = AutoSizeMode.GrowAndShrink;
            materialButton_debugging.Density = MaterialSkin.Controls.MaterialButton.MaterialButtonDensity.Default;
            materialButton_debugging.Depth = 0;
            materialButton_debugging.HighEmphasis = true;
            materialButton_debugging.Icon = Properties.Resources.preview;
            materialButton_debugging.Location = new Point(293, 7);
            materialButton_debugging.Margin = new Padding(4, 6, 4, 6);
            materialButton_debugging.MouseState = MaterialSkin.MouseState.HOVER;
            materialButton_debugging.Name = "materialButton_debugging";
            materialButton_debugging.NoAccentTextColor = Color.Empty;
            materialButton_debugging.Size = new Size(39, 35);
            materialButton_debugging.TabIndex = 32;
            materialButton_debugging.TabStop = false;
            materialButton_debugging.Type = MaterialSkin.Controls.MaterialButton.MaterialButtonType.Contained;
            materialButton_debugging.UseAccentColor = false;
            materialButton_debugging.UseVisualStyleBackColor = true;
            materialButton_debugging.Click += materialButton_debugging_Click;
            // 
            // materialButton_shortcut_4
            // 
            materialButton_shortcut_4.AutoSize = false;
            materialButton_shortcut_4.AutoSizeMode = AutoSizeMode.GrowAndShrink;
            materialButton_shortcut_4.Density = MaterialSkin.Controls.MaterialButton.MaterialButtonDensity.Default;
            materialButton_shortcut_4.Depth = 0;
            materialButton_shortcut_4.HighEmphasis = true;
            materialButton_shortcut_4.Icon = null;
            materialButton_shortcut_4.Location = new Point(259, 174);
            materialButton_shortcut_4.Margin = new Padding(4, 6, 4, 6);
            materialButton_shortcut_4.MouseState = MaterialSkin.MouseState.HOVER;
            materialButton_shortcut_4.Name = "materialButton_shortcut_4";
            materialButton_shortcut_4.NoAccentTextColor = Color.Empty;
            materialButton_shortcut_4.Size = new Size(73, 36);
            materialButton_shortcut_4.TabIndex = 30;
            materialButton_shortcut_4.TabStop = false;
            materialButton_shortcut_4.Text = "홈페이지4";
            materialButton_shortcut_4.Type = MaterialSkin.Controls.MaterialButton.MaterialButtonType.Contained;
            materialButton_shortcut_4.UseAccentColor = false;
            materialButton_shortcut_4.UseVisualStyleBackColor = true;
            materialButton_shortcut_4.Click += materialButton_shortcut_Click;
            // 
            // button_browser_1
            //
            button_browser_1.AccessibleName = "본클라 웹페이지 보기";
            button_browser_1.AutoSize = false;
            button_browser_1.AutoSizeMode = AutoSizeMode.GrowAndShrink;
            button_browser_1.Density = MaterialSkin.Controls.MaterialButton.MaterialButtonDensity.Default;
            button_browser_1.Depth = 0;
            button_browser_1.HighEmphasis = false;
            button_browser_1.Margin = new Padding(4, 6, 4, 6);
            button_browser_1.MouseState = MaterialSkin.MouseState.HOVER;
            button_browser_1.NoAccentTextColor = Color.Empty;
            button_browser_1.Type = MaterialSkin.Controls.MaterialButton.MaterialButtonType.Contained;
            button_browser_1.UseAccentColor = false;
            button_browser_1.UseVisualStyleBackColor = true;
            button_browser_1.Location = new Point(236, 48);
            button_browser_1.Name = "button_browser_1";
            button_browser_1.Size = new Size(44, 35);
            button_browser_1.TabIndex = 19;
            button_browser_1.TabStop = false;
            button_browser_1.Click += AccountAction_Click;
            //
            // materialButton_shortcut_3
            // 
            materialButton_shortcut_3.AutoSize = false;
            materialButton_shortcut_3.AutoSizeMode = AutoSizeMode.GrowAndShrink;
            materialButton_shortcut_3.Density = MaterialSkin.Controls.MaterialButton.MaterialButtonDensity.Default;
            materialButton_shortcut_3.Depth = 0;
            materialButton_shortcut_3.HighEmphasis = true;
            materialButton_shortcut_3.Icon = null;
            materialButton_shortcut_3.Location = new Point(179, 174);
            materialButton_shortcut_3.Margin = new Padding(4, 6, 4, 6);
            materialButton_shortcut_3.MouseState = MaterialSkin.MouseState.HOVER;
            materialButton_shortcut_3.Name = "materialButton_shortcut_3";
            materialButton_shortcut_3.NoAccentTextColor = Color.Empty;
            materialButton_shortcut_3.Size = new Size(73, 36);
            materialButton_shortcut_3.TabIndex = 29;
            materialButton_shortcut_3.TabStop = false;
            materialButton_shortcut_3.Text = "홈페이지3";
            materialButton_shortcut_3.Type = MaterialSkin.Controls.MaterialButton.MaterialButtonType.Contained;
            materialButton_shortcut_3.UseAccentColor = false;
            materialButton_shortcut_3.UseVisualStyleBackColor = true;
            materialButton_shortcut_3.Click += materialButton_shortcut_Click;
            // 
            // button_start_1
            //
            button_start_1.AccessibleName = "본클라 게임 실행";
            button_start_1.AutoSize = false;
            button_start_1.AutoSizeMode = AutoSizeMode.GrowAndShrink;
            button_start_1.Density = MaterialSkin.Controls.MaterialButton.MaterialButtonDensity.Default;
            button_start_1.Depth = 0;
            button_start_1.HighEmphasis = false;
            button_start_1.Icon = (Image)resources.GetObject("materialButton_start_1.Icon");
            button_start_1.Margin = new Padding(4, 6, 4, 6);
            button_start_1.MouseState = MaterialSkin.MouseState.HOVER;
            button_start_1.NoAccentTextColor = Color.Empty;
            button_start_1.Type = MaterialSkin.Controls.MaterialButton.MaterialButtonType.Contained;
            button_start_1.UseAccentColor = false;
            button_start_1.UseVisualStyleBackColor = true;
            button_start_1.Location = new Point(288, 48);
            button_start_1.Name = "button_start_1";
            button_start_1.Size = new Size(44, 35);
            button_start_1.TabIndex = 20;
            button_start_1.TabStop = false;
            button_start_1.Click += AccountAction_Click;
            //
            // button_browser_3
            //
            button_browser_3.AccessibleName = "3클라 웹페이지 보기";
            button_browser_3.AutoSize = false;
            button_browser_3.AutoSizeMode = AutoSizeMode.GrowAndShrink;
            button_browser_3.Density = MaterialSkin.Controls.MaterialButton.MaterialButtonDensity.Default;
            button_browser_3.Depth = 0;
            button_browser_3.HighEmphasis = false;
            button_browser_3.Margin = new Padding(4, 6, 4, 6);
            button_browser_3.MouseState = MaterialSkin.MouseState.HOVER;
            button_browser_3.NoAccentTextColor = Color.Empty;
            button_browser_3.Type = MaterialSkin.Controls.MaterialButton.MaterialButtonType.Contained;
            button_browser_3.UseAccentColor = false;
            button_browser_3.UseVisualStyleBackColor = true;
            button_browser_3.Location = new Point(236, 130);
            button_browser_3.Name = "button_browser_3";
            button_browser_3.Size = new Size(44, 35);
            button_browser_3.TabIndex = 25;
            button_browser_3.TabStop = false;
            button_browser_3.Click += AccountAction_Click;
            //
            // materialComboBox_account_3
            // 
            materialComboBox_account_3.AutoResize = false;
            materialComboBox_account_3.BackColor = Color.FromArgb(255, 255, 255);
            materialComboBox_account_3.Depth = 0;
            materialComboBox_account_3.DrawMode = DrawMode.OwnerDrawVariable;
            materialComboBox_account_3.DropDownHeight = 118;
            materialComboBox_account_3.DropDownStyle = ComboBoxStyle.DropDownList;
            materialComboBox_account_3.DropDownWidth = 121;
            materialComboBox_account_3.Font = new Font("Microsoft Sans Serif", 14F, FontStyle.Bold, GraphicsUnit.Pixel);
            materialComboBox_account_3.ForeColor = Color.FromArgb(222, 0, 0, 0);
            materialComboBox_account_3.FormattingEnabled = true;
            materialComboBox_account_3.Hint = "계정3";
            materialComboBox_account_3.IntegralHeight = false;
            materialComboBox_account_3.ItemHeight = 29;
            materialComboBox_account_3.Location = new Point(18, 130);
            materialComboBox_account_3.MaxDropDownItems = 4;
            materialComboBox_account_3.MouseState = MaterialSkin.MouseState.OUT;
            materialComboBox_account_3.Name = "materialComboBox_account_3";
            materialComboBox_account_3.Size = new Size(210, 35);
            materialComboBox_account_3.StartIndex = 0;
            materialComboBox_account_3.TabIndex = 24;
            materialComboBox_account_3.TabStop = false;
            materialComboBox_account_3.UseTallSize = false;
            materialComboBox_account_3.SelectedIndexChanged += materialComboBox_account_SelectedIndexChanged;
            // 
            // button_browser_2
            //
            button_browser_2.AccessibleName = "2클라 웹페이지 보기";
            button_browser_2.AutoSize = false;
            button_browser_2.AutoSizeMode = AutoSizeMode.GrowAndShrink;
            button_browser_2.Density = MaterialSkin.Controls.MaterialButton.MaterialButtonDensity.Default;
            button_browser_2.Depth = 0;
            button_browser_2.HighEmphasis = false;
            button_browser_2.Margin = new Padding(4, 6, 4, 6);
            button_browser_2.MouseState = MaterialSkin.MouseState.HOVER;
            button_browser_2.NoAccentTextColor = Color.Empty;
            button_browser_2.Type = MaterialSkin.Controls.MaterialButton.MaterialButtonType.Contained;
            button_browser_2.UseAccentColor = false;
            button_browser_2.UseVisualStyleBackColor = true;
            button_browser_2.Location = new Point(236, 89);
            button_browser_2.Name = "button_browser_2";
            button_browser_2.Size = new Size(44, 35);
            button_browser_2.TabIndex = 22;
            button_browser_2.TabStop = false;
            button_browser_2.Click += AccountAction_Click;
            //
            // materialComboBox_account_2
            // 
            materialComboBox_account_2.AutoResize = false;
            materialComboBox_account_2.BackColor = Color.FromArgb(255, 255, 255);
            materialComboBox_account_2.Depth = 0;
            materialComboBox_account_2.DrawMode = DrawMode.OwnerDrawVariable;
            materialComboBox_account_2.DropDownHeight = 118;
            materialComboBox_account_2.DropDownStyle = ComboBoxStyle.DropDownList;
            materialComboBox_account_2.DropDownWidth = 121;
            materialComboBox_account_2.Font = new Font("Microsoft Sans Serif", 14F, FontStyle.Bold, GraphicsUnit.Pixel);
            materialComboBox_account_2.ForeColor = Color.FromArgb(222, 0, 0, 0);
            materialComboBox_account_2.FormattingEnabled = true;
            materialComboBox_account_2.Hint = "계정2";
            materialComboBox_account_2.IntegralHeight = false;
            materialComboBox_account_2.ItemHeight = 29;
            materialComboBox_account_2.Location = new Point(18, 89);
            materialComboBox_account_2.MaxDropDownItems = 4;
            materialComboBox_account_2.MouseState = MaterialSkin.MouseState.OUT;
            materialComboBox_account_2.Name = "materialComboBox_account_2";
            materialComboBox_account_2.Size = new Size(210, 35);
            materialComboBox_account_2.StartIndex = 0;
            materialComboBox_account_2.TabIndex = 21;
            materialComboBox_account_2.TabStop = false;
            materialComboBox_account_2.UseTallSize = false;
            materialComboBox_account_2.SelectedIndexChanged += materialComboBox_account_SelectedIndexChanged;
            // 
            // materialComboBox_account_1
            // 
            materialComboBox_account_1.AutoResize = false;
            materialComboBox_account_1.BackColor = Color.FromArgb(255, 255, 255);
            materialComboBox_account_1.Depth = 0;
            materialComboBox_account_1.DrawMode = DrawMode.OwnerDrawVariable;
            materialComboBox_account_1.DropDownHeight = 118;
            materialComboBox_account_1.DropDownStyle = ComboBoxStyle.DropDownList;
            materialComboBox_account_1.DropDownWidth = 121;
            materialComboBox_account_1.Font = new Font("Microsoft Sans Serif", 14F, FontStyle.Bold, GraphicsUnit.Pixel);
            materialComboBox_account_1.ForeColor = Color.FromArgb(222, 0, 0, 0);
            materialComboBox_account_1.FormattingEnabled = true;
            materialComboBox_account_1.Hint = "계정1";
            materialComboBox_account_1.IntegralHeight = false;
            materialComboBox_account_1.ItemHeight = 29;
            materialComboBox_account_1.Location = new Point(18, 48);
            materialComboBox_account_1.MaxDropDownItems = 4;
            materialComboBox_account_1.MouseState = MaterialSkin.MouseState.OUT;
            materialComboBox_account_1.Name = "materialComboBox_account_1";
            materialComboBox_account_1.Size = new Size(210, 35);
            materialComboBox_account_1.StartIndex = 0;
            materialComboBox_account_1.TabIndex = 18;
            materialComboBox_account_1.TabStop = false;
            materialComboBox_account_1.UseTallSize = false;
            materialComboBox_account_1.SelectedIndexChanged += materialComboBox_account_SelectedIndexChanged;
            // 
            // radio_preset_4
            // 
            radio_preset_4.AutoSize = true;
            radio_preset_4.Depth = 0;
            radio_preset_4.Location = new Point(153, 6);
            radio_preset_4.Margin = new Padding(0);
            radio_preset_4.MouseLocation = new Point(-1, -1);
            radio_preset_4.MouseState = MaterialSkin.MouseState.HOVER;
            radio_preset_4.Name = "radio_preset_4";
            radio_preset_4.Ripple = true;
            radio_preset_4.Size = new Size(44, 37);
            radio_preset_4.TabIndex = 7;
            radio_preset_4.TabStop = true;
            radio_preset_4.Tag = "4";
            radio_preset_4.Text = "4";
            radio_preset_4.UseVisualStyleBackColor = true;
            radio_preset_4.CheckedChanged += radio_preset_CheckedChanged;
            // 
            // radio_preset_3
            // 
            radio_preset_3.AutoSize = true;
            radio_preset_3.Depth = 0;
            radio_preset_3.Location = new Point(107, 6);
            radio_preset_3.Margin = new Padding(0);
            radio_preset_3.MouseLocation = new Point(-1, -1);
            radio_preset_3.MouseState = MaterialSkin.MouseState.HOVER;
            radio_preset_3.Name = "radio_preset_3";
            radio_preset_3.Ripple = true;
            radio_preset_3.Size = new Size(44, 37);
            radio_preset_3.TabIndex = 6;
            radio_preset_3.TabStop = true;
            radio_preset_3.Tag = "3";
            radio_preset_3.Text = "3";
            radio_preset_3.UseVisualStyleBackColor = true;
            radio_preset_3.CheckedChanged += radio_preset_CheckedChanged;
            // 
            // radio_preset_2
            // 
            radio_preset_2.AutoSize = true;
            radio_preset_2.Depth = 0;
            radio_preset_2.Location = new Point(61, 6);
            radio_preset_2.Margin = new Padding(0);
            radio_preset_2.MouseLocation = new Point(-1, -1);
            radio_preset_2.MouseState = MaterialSkin.MouseState.HOVER;
            radio_preset_2.Name = "radio_preset_2";
            radio_preset_2.Ripple = true;
            radio_preset_2.Size = new Size(44, 37);
            radio_preset_2.TabIndex = 5;
            radio_preset_2.TabStop = true;
            radio_preset_2.Tag = "2";
            radio_preset_2.Text = "2";
            radio_preset_2.UseVisualStyleBackColor = true;
            radio_preset_2.CheckedChanged += radio_preset_CheckedChanged;
            // 
            // radio_preset_1
            // 
            radio_preset_1.AutoSize = true;
            radio_preset_1.Checked = true;
            radio_preset_1.Depth = 0;
            radio_preset_1.Location = new Point(15, 6);
            radio_preset_1.Margin = new Padding(0);
            radio_preset_1.MouseLocation = new Point(-1, -1);
            radio_preset_1.MouseState = MaterialSkin.MouseState.HOVER;
            radio_preset_1.Name = "radio_preset_1";
            radio_preset_1.Ripple = true;
            radio_preset_1.Size = new Size(44, 37);
            radio_preset_1.TabIndex = 4;
            radio_preset_1.TabStop = true;
            radio_preset_1.Tag = "1";
            radio_preset_1.Text = "1";
            radio_preset_1.UseVisualStyleBackColor = true;
            radio_preset_1.CheckedChanged += radio_preset_CheckedChanged;
            // 
            // tabPage_extension
            // 
            tabPage_extension.AutoScroll = true;
            tabPage_extension.BackColor = Color.White;
            tabPage_extension.Controls.Add(tableLayoutPanel_extension);
            tabPage_extension.ImageKey = "extension.png";
            tabPage_extension.Location = new Point(4, 31);
            tabPage_extension.Name = "tabPage_extension";
            tabPage_extension.Padding = new Padding(3);
            tabPage_extension.Size = new Size(398, 218);
            tabPage_extension.TabIndex = 6;
            tabPage_extension.Text = "추가기능";
            //
            // tableLayoutPanel_extension
            //
            tableLayoutPanel_extension.ColumnCount = 1;
            tableLayoutPanel_extension.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
            tableLayoutPanel_extension.Controls.Add(tableLayoutPanel_extensionRows, 0, 0);
            tableLayoutPanel_extension.Dock = DockStyle.Fill;
            tableLayoutPanel_extension.Name = "tableLayoutPanel_extension";
            tableLayoutPanel_extension.RowCount = 1;
            tableLayoutPanel_extension.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));
            tableLayoutPanel_extension.TabIndex = 0;
            //
            // tableLayoutPanel_extensionRows
            //
            tableLayoutPanel_extensionRows.Anchor = AnchorStyles.None;
            tableLayoutPanel_extensionRows.AutoSize = true;
            tableLayoutPanel_extensionRows.AutoSizeMode = AutoSizeMode.GrowAndShrink;
            tableLayoutPanel_extensionRows.ColumnCount = 2;
            tableLayoutPanel_extensionRows.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            tableLayoutPanel_extensionRows.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            tableLayoutPanel_extensionRows.Controls.Add(materialCheckbox_extension_mouseConfinement, 0, 0);
            tableLayoutPanel_extensionRows.Controls.Add(materialButton_extension_mouseConfinement, 1, 0);
            tableLayoutPanel_extensionRows.Controls.Add(materialCheckbox_extension_windowSwitch, 0, 1);
            tableLayoutPanel_extensionRows.Controls.Add(materialButton_extension_windowSwitch, 1, 1);
            tableLayoutPanel_extensionRows.Controls.Add(materialCheckbox_extension_windowPlacement, 0, 2);
            tableLayoutPanel_extensionRows.Controls.Add(materialButton_extension_windowPlacement, 1, 2);
            tableLayoutPanel_extensionRows.Margin = new Padding(0);
            tableLayoutPanel_extensionRows.Name = "tableLayoutPanel_extensionRows";
            tableLayoutPanel_extensionRows.RowCount = 3;
            tableLayoutPanel_extensionRows.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            tableLayoutPanel_extensionRows.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            tableLayoutPanel_extensionRows.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            tableLayoutPanel_extensionRows.TabIndex = 0;
            //
            // materialCheckbox_extension_mouseConfinement
            //
            materialCheckbox_extension_mouseConfinement.AccessibleName = "마우스 가두기 사용";
            materialCheckbox_extension_mouseConfinement.Anchor = AnchorStyles.None;
            materialCheckbox_extension_mouseConfinement.AutoSize = false;
            materialCheckbox_extension_mouseConfinement.Enabled = false;
            materialCheckbox_extension_mouseConfinement.Margin = new Padding(4, 0, 0, 0);
            materialCheckbox_extension_mouseConfinement.Name = "materialCheckbox_extension_mouseConfinement";
            materialCheckbox_extension_mouseConfinement.Size = new Size(36, 36);
            materialCheckbox_extension_mouseConfinement.TabIndex = 0;
            materialCheckbox_extension_mouseConfinement.UseVisualStyleBackColor = true;
            //
            // materialButton_extension_mouseConfinement
            //
            materialButton_extension_mouseConfinement.AutoSize = false;
            materialButton_extension_mouseConfinement.AutoSizeMode = AutoSizeMode.GrowAndShrink;
            materialButton_extension_mouseConfinement.Density = MaterialSkin.Controls.MaterialButton.MaterialButtonDensity.Default;
            materialButton_extension_mouseConfinement.Depth = 0;
            materialButton_extension_mouseConfinement.Enabled = false;
            materialButton_extension_mouseConfinement.HighEmphasis = true;
            materialButton_extension_mouseConfinement.Margin = new Padding(4, 6, 4, 6);
            materialButton_extension_mouseConfinement.MouseState = MaterialSkin.MouseState.HOVER;
            materialButton_extension_mouseConfinement.Name = "materialButton_extension_mouseConfinement";
            materialButton_extension_mouseConfinement.NoAccentTextColor = Color.Empty;
            materialButton_extension_mouseConfinement.Size = new Size(155, 36);
            materialButton_extension_mouseConfinement.TabIndex = 1;
            materialButton_extension_mouseConfinement.Text = "마우스 가두기";
            materialButton_extension_mouseConfinement.Type = MaterialSkin.Controls.MaterialButton.MaterialButtonType.Contained;
            materialButton_extension_mouseConfinement.UseAccentColor = false;
            materialButton_extension_mouseConfinement.UseVisualStyleBackColor = true;
            //
            // materialCheckbox_extension_windowSwitch
            //
            materialCheckbox_extension_windowSwitch.AccessibleName = "창 전환 사용";
            materialCheckbox_extension_windowSwitch.Anchor = AnchorStyles.None;
            materialCheckbox_extension_windowSwitch.AutoSize = false;
            materialCheckbox_extension_windowSwitch.Enabled = false;
            materialCheckbox_extension_windowSwitch.Margin = new Padding(4, 0, 0, 0);
            materialCheckbox_extension_windowSwitch.Name = "materialCheckbox_extension_windowSwitch";
            materialCheckbox_extension_windowSwitch.Size = new Size(36, 36);
            materialCheckbox_extension_windowSwitch.TabIndex = 2;
            materialCheckbox_extension_windowSwitch.UseVisualStyleBackColor = true;
            //
            // materialButton_extension_windowSwitch
            //
            materialButton_extension_windowSwitch.AutoSize = false;
            materialButton_extension_windowSwitch.AutoSizeMode = AutoSizeMode.GrowAndShrink;
            materialButton_extension_windowSwitch.Density = MaterialSkin.Controls.MaterialButton.MaterialButtonDensity.Default;
            materialButton_extension_windowSwitch.Depth = 0;
            materialButton_extension_windowSwitch.Enabled = false;
            materialButton_extension_windowSwitch.HighEmphasis = true;
            materialButton_extension_windowSwitch.Margin = new Padding(4, 6, 4, 6);
            materialButton_extension_windowSwitch.MouseState = MaterialSkin.MouseState.HOVER;
            materialButton_extension_windowSwitch.Name = "materialButton_extension_windowSwitch";
            materialButton_extension_windowSwitch.NoAccentTextColor = Color.Empty;
            materialButton_extension_windowSwitch.Size = new Size(155, 36);
            materialButton_extension_windowSwitch.TabIndex = 3;
            materialButton_extension_windowSwitch.Text = "창 전환";
            materialButton_extension_windowSwitch.Type = MaterialSkin.Controls.MaterialButton.MaterialButtonType.Contained;
            materialButton_extension_windowSwitch.UseAccentColor = false;
            materialButton_extension_windowSwitch.UseVisualStyleBackColor = true;
            //
            // materialCheckbox_extension_windowPlacement
            //
            materialCheckbox_extension_windowPlacement.AccessibleName = "창 위치 저장 사용";
            materialCheckbox_extension_windowPlacement.Anchor = AnchorStyles.None;
            materialCheckbox_extension_windowPlacement.AutoSize = false;
            materialCheckbox_extension_windowPlacement.Enabled = false;
            materialCheckbox_extension_windowPlacement.Margin = new Padding(4, 0, 0, 0);
            materialCheckbox_extension_windowPlacement.Name = "materialCheckbox_extension_windowPlacement";
            materialCheckbox_extension_windowPlacement.Size = new Size(36, 36);
            materialCheckbox_extension_windowPlacement.TabIndex = 4;
            materialCheckbox_extension_windowPlacement.UseVisualStyleBackColor = true;
            //
            // materialButton_extension_windowPlacement
            //
            materialButton_extension_windowPlacement.AutoSize = false;
            materialButton_extension_windowPlacement.AutoSizeMode = AutoSizeMode.GrowAndShrink;
            materialButton_extension_windowPlacement.Density = MaterialSkin.Controls.MaterialButton.MaterialButtonDensity.Default;
            materialButton_extension_windowPlacement.Depth = 0;
            materialButton_extension_windowPlacement.Enabled = false;
            materialButton_extension_windowPlacement.HighEmphasis = true;
            materialButton_extension_windowPlacement.Margin = new Padding(4, 6, 4, 6);
            materialButton_extension_windowPlacement.MouseState = MaterialSkin.MouseState.HOVER;
            materialButton_extension_windowPlacement.Name = "materialButton_extension_windowPlacement";
            materialButton_extension_windowPlacement.NoAccentTextColor = Color.Empty;
            materialButton_extension_windowPlacement.Size = new Size(155, 36);
            materialButton_extension_windowPlacement.TabIndex = 5;
            materialButton_extension_windowPlacement.Text = "창 위치 저장";
            materialButton_extension_windowPlacement.Type = MaterialSkin.Controls.MaterialButton.MaterialButtonType.Contained;
            materialButton_extension_windowPlacement.UseAccentColor = false;
            materialButton_extension_windowPlacement.UseVisualStyleBackColor = true;
            // 
            // tabPage_settings
            // 
            tabPage_settings.AutoScroll = true;
            tabPage_settings.BackColor = Color.White;
            tabPage_settings.Controls.Add(tableLayoutPanel_settings);
            tabPage_settings.ImageKey = "outline_settings_black_24dp.png";
            tabPage_settings.Location = new Point(4, 31);
            tabPage_settings.Name = "tabPage_settings";
            tabPage_settings.Padding = new Padding(3);
            tabPage_settings.Size = new Size(398, 218);
            tabPage_settings.TabIndex = 1;
            tabPage_settings.Text = "설정";
            //
            // tableLayoutPanel_settings
            //
            tableLayoutPanel_settings.ColumnCount = 1;
            tableLayoutPanel_settings.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
            tableLayoutPanel_settings.Controls.Add(flowLayoutPanel_settings, 0, 0);
            tableLayoutPanel_settings.Dock = DockStyle.Fill;
            tableLayoutPanel_settings.Name = "tableLayoutPanel_settings";
            tableLayoutPanel_settings.RowCount = 1;
            tableLayoutPanel_settings.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));
            tableLayoutPanel_settings.TabIndex = 0;
            //
            // flowLayoutPanel_settings
            //
            flowLayoutPanel_settings.Anchor = AnchorStyles.None;
            flowLayoutPanel_settings.AutoSize = true;
            flowLayoutPanel_settings.AutoSizeMode = AutoSizeMode.GrowAndShrink;
            flowLayoutPanel_settings.Controls.Add(materialButton_setting_account);
            flowLayoutPanel_settings.Controls.Add(materialButton_setting_client);
            flowLayoutPanel_settings.Controls.Add(materialButton_setting_shortcut);
            flowLayoutPanel_settings.Controls.Add(materialButton_setting_startup);
            flowLayoutPanel_settings.FlowDirection = FlowDirection.TopDown;
            flowLayoutPanel_settings.Margin = new Padding(0);
            flowLayoutPanel_settings.Name = "flowLayoutPanel_settings";
            flowLayoutPanel_settings.TabIndex = 0;
            flowLayoutPanel_settings.WrapContents = false;
            //
            // materialButton_setting_startup
            //
            materialButton_setting_startup.AutoSize = false;
            materialButton_setting_startup.AutoSizeMode = AutoSizeMode.GrowAndShrink;
            materialButton_setting_startup.Density = MaterialSkin.Controls.MaterialButton.MaterialButtonDensity.Default;
            materialButton_setting_startup.Depth = 0;
            materialButton_setting_startup.HighEmphasis = true;
            materialButton_setting_startup.Icon = (Image)resources.GetObject("materialButton_start_1.Icon");
            materialButton_setting_startup.Margin = new Padding(4, 6, 4, 6);
            materialButton_setting_startup.MouseState = MaterialSkin.MouseState.HOVER;
            materialButton_setting_startup.Name = "materialButton_setting_startup";
            materialButton_setting_startup.NoAccentTextColor = Color.Empty;
            materialButton_setting_startup.Size = new Size(155, 36);
            materialButton_setting_startup.TabIndex = 35;
            materialButton_setting_startup.Text = "시작 프로그램 등록";
            materialButton_setting_startup.Type = MaterialSkin.Controls.MaterialButton.MaterialButtonType.Contained;
            materialButton_setting_startup.UseAccentColor = false;
            materialButton_setting_startup.UseVisualStyleBackColor = true;
            materialButton_setting_startup.Click += materialButton_setting_startup_Click;
            // 
            // materialButton_setting_shortcut
            // 
            materialButton_setting_shortcut.AutoSize = false;
            materialButton_setting_shortcut.AutoSizeMode = AutoSizeMode.GrowAndShrink;
            materialButton_setting_shortcut.Density = MaterialSkin.Controls.MaterialButton.MaterialButtonDensity.Default;
            materialButton_setting_shortcut.Depth = 0;
            materialButton_setting_shortcut.HighEmphasis = true;
            materialButton_setting_shortcut.Icon = (Image)resources.GetObject("materialButton_setting_shortcut.Icon");
            materialButton_setting_shortcut.Location = new Point(98, 152);
            materialButton_setting_shortcut.Margin = new Padding(4, 6, 4, 6);
            materialButton_setting_shortcut.MouseState = MaterialSkin.MouseState.HOVER;
            materialButton_setting_shortcut.Name = "materialButton_setting_shortcut";
            materialButton_setting_shortcut.NoAccentTextColor = Color.Empty;
            materialButton_setting_shortcut.Size = new Size(155, 36);
            materialButton_setting_shortcut.TabIndex = 34;
            materialButton_setting_shortcut.Text = "나만의 바로가기";
            materialButton_setting_shortcut.Type = MaterialSkin.Controls.MaterialButton.MaterialButtonType.Contained;
            materialButton_setting_shortcut.UseAccentColor = false;
            materialButton_setting_shortcut.UseVisualStyleBackColor = true;
            materialButton_setting_shortcut.Click += materialButton_setting_Click;
            // 
            // materialButton_setting_client
            // 
            materialButton_setting_client.AutoSize = false;
            materialButton_setting_client.AutoSizeMode = AutoSizeMode.GrowAndShrink;
            materialButton_setting_client.Density = MaterialSkin.Controls.MaterialButton.MaterialButtonDensity.Default;
            materialButton_setting_client.Depth = 0;
            materialButton_setting_client.HighEmphasis = true;
            materialButton_setting_client.Icon = (Image)resources.GetObject("materialButton_setting_client.Icon");
            materialButton_setting_client.Location = new Point(98, 104);
            materialButton_setting_client.Margin = new Padding(4, 6, 4, 6);
            materialButton_setting_client.MouseState = MaterialSkin.MouseState.HOVER;
            materialButton_setting_client.Name = "materialButton_setting_client";
            materialButton_setting_client.NoAccentTextColor = Color.Empty;
            materialButton_setting_client.Size = new Size(155, 36);
            materialButton_setting_client.TabIndex = 33;
            materialButton_setting_client.Text = "클라이언트 설정";
            materialButton_setting_client.Type = MaterialSkin.Controls.MaterialButton.MaterialButtonType.Contained;
            materialButton_setting_client.UseAccentColor = false;
            materialButton_setting_client.UseVisualStyleBackColor = true;
            materialButton_setting_client.Click += materialButton_setting_Click;
            // 
            // materialButton_setting_account
            // 
            materialButton_setting_account.AutoSize = false;
            materialButton_setting_account.AutoSizeMode = AutoSizeMode.GrowAndShrink;
            materialButton_setting_account.Density = MaterialSkin.Controls.MaterialButton.MaterialButtonDensity.Default;
            materialButton_setting_account.Depth = 0;
            materialButton_setting_account.HighEmphasis = true;
            materialButton_setting_account.Icon = (Image)resources.GetObject("materialButton_setting_account.Icon");
            materialButton_setting_account.Location = new Point(98, 56);
            materialButton_setting_account.Margin = new Padding(4, 6, 4, 6);
            materialButton_setting_account.MouseState = MaterialSkin.MouseState.HOVER;
            materialButton_setting_account.Name = "materialButton_setting_account";
            materialButton_setting_account.NoAccentTextColor = Color.Empty;
            materialButton_setting_account.Size = new Size(155, 36);
            materialButton_setting_account.TabIndex = 32;
            materialButton_setting_account.Text = "계정 추가 및 삭제";
            materialButton_setting_account.Type = MaterialSkin.Controls.MaterialButton.MaterialButtonType.Contained;
            materialButton_setting_account.UseAccentColor = false;
            materialButton_setting_account.UseVisualStyleBackColor = true;
            materialButton_setting_account.Click += materialButton_setting_Click;
            // 
            // tabPage_help
            // 
            tabPage_help.BackColor = Color.White;
            tabPage_help.Controls.Add(linkLabel1);
            tabPage_help.Controls.Add(materialButton_blog);
            tabPage_help.Controls.Add(materialButton_gitHub);
            tabPage_help.Controls.Add(materialButton_license);
            tabPage_help.Controls.Add(materialButton_patchNote);
            tabPage_help.Controls.Add(label_version_latest);
            tabPage_help.Controls.Add(label_version_current);
            tabPage_help.Controls.Add(materialLabel1);
            tabPage_help.Controls.Add(pictureBox3);
            tabPage_help.Controls.Add(materialButton_question_kakao);
            tabPage_help.ImageKey = "outline_help_outline_black_24dp.png";
            tabPage_help.Location = new Point(4, 31);
            tabPage_help.Name = "tabPage_help";
            tabPage_help.Padding = new Padding(3);
            tabPage_help.Size = new Size(398, 218);
            tabPage_help.TabIndex = 2;
            tabPage_help.Text = "정보및문의";
            // 
            // linkLabel1
            // 
            linkLabel1.AutoSize = true;
            linkLabel1.Location = new Point(75, 232);
            linkLabel1.Name = "linkLabel1";
            linkLabel1.Size = new Size(200, 15);
            linkLabel1.TabIndex = 19;
            linkLabel1.TabStop = true;
            linkLabel1.Text = "Created logo at LogoMakr.com/app";
            linkLabel1.LinkClicked += linkLabel1_LinkClicked;
            // 
            // materialButton_blog
            // 
            materialButton_blog.AutoSize = false;
            materialButton_blog.AutoSizeMode = AutoSizeMode.GrowAndShrink;
            materialButton_blog.Density = MaterialSkin.Controls.MaterialButton.MaterialButtonDensity.Default;
            materialButton_blog.Depth = 0;
            materialButton_blog.HighEmphasis = true;
            materialButton_blog.Icon = (Image)resources.GetObject("materialButton_blog.Icon");
            materialButton_blog.Location = new Point(14, 161);
            materialButton_blog.Margin = new Padding(4, 6, 4, 6);
            materialButton_blog.MouseState = MaterialSkin.MouseState.HOVER;
            materialButton_blog.Name = "materialButton_blog";
            materialButton_blog.NoAccentTextColor = Color.Empty;
            materialButton_blog.Size = new Size(93, 36);
            materialButton_blog.TabIndex = 18;
            materialButton_blog.Text = "blog";
            materialButton_blog.Type = MaterialSkin.Controls.MaterialButton.MaterialButtonType.Contained;
            materialButton_blog.UseAccentColor = false;
            materialButton_blog.UseVisualStyleBackColor = true;
            materialButton_blog.Click += materialButton_blog_Click;
            // 
            // materialButton_gitHub
            // 
            materialButton_gitHub.AutoSize = false;
            materialButton_gitHub.AutoSizeMode = AutoSizeMode.GrowAndShrink;
            materialButton_gitHub.Density = MaterialSkin.Controls.MaterialButton.MaterialButtonDensity.Default;
            materialButton_gitHub.Depth = 0;
            materialButton_gitHub.HighEmphasis = true;
            materialButton_gitHub.Icon = (Image)resources.GetObject("materialButton_gitHub.Icon");
            materialButton_gitHub.Location = new Point(112, 161);
            materialButton_gitHub.Margin = new Padding(4, 6, 4, 6);
            materialButton_gitHub.MouseState = MaterialSkin.MouseState.HOVER;
            materialButton_gitHub.Name = "materialButton_gitHub";
            materialButton_gitHub.NoAccentTextColor = Color.Empty;
            materialButton_gitHub.Size = new Size(93, 36);
            materialButton_gitHub.TabIndex = 17;
            materialButton_gitHub.Text = "GitHub";
            materialButton_gitHub.Type = MaterialSkin.Controls.MaterialButton.MaterialButtonType.Contained;
            materialButton_gitHub.UseAccentColor = false;
            materialButton_gitHub.UseVisualStyleBackColor = true;
            materialButton_gitHub.Click += materialButton_gitHub_Click;
            // 
            // materialButton_license
            // 
            materialButton_license.AutoSize = false;
            materialButton_license.AutoSizeMode = AutoSizeMode.GrowAndShrink;
            materialButton_license.Density = MaterialSkin.Controls.MaterialButton.MaterialButtonDensity.Dense;
            materialButton_license.Depth = 0;
            materialButton_license.HighEmphasis = true;
            materialButton_license.Icon = null;
            materialButton_license.Location = new Point(279, 164);
            materialButton_license.Margin = new Padding(4, 6, 4, 6);
            materialButton_license.MouseState = MaterialSkin.MouseState.HOVER;
            materialButton_license.Name = "materialButton_license";
            materialButton_license.NoAccentTextColor = Color.Empty;
            materialButton_license.Size = new Size(58, 32);
            materialButton_license.TabIndex = 16;
            materialButton_license.Text = "라이선스";
            materialButton_license.Type = MaterialSkin.Controls.MaterialButton.MaterialButtonType.Contained;
            materialButton_license.UseAccentColor = false;
            materialButton_license.UseVisualStyleBackColor = true;
            materialButton_license.Click += materialButton_license_Click;
            // 
            // materialButton_patchNote
            // 
            materialButton_patchNote.AutoSize = false;
            materialButton_patchNote.AutoSizeMode = AutoSizeMode.GrowAndShrink;
            materialButton_patchNote.Density = MaterialSkin.Controls.MaterialButton.MaterialButtonDensity.Dense;
            materialButton_patchNote.Depth = 0;
            materialButton_patchNote.HighEmphasis = true;
            materialButton_patchNote.Icon = null;
            materialButton_patchNote.Location = new Point(217, 164);
            materialButton_patchNote.Margin = new Padding(4, 6, 4, 6);
            materialButton_patchNote.MouseState = MaterialSkin.MouseState.HOVER;
            materialButton_patchNote.Name = "materialButton_patchNote";
            materialButton_patchNote.NoAccentTextColor = Color.Empty;
            materialButton_patchNote.Size = new Size(58, 32);
            materialButton_patchNote.TabIndex = 15;
            materialButton_patchNote.Text = "패치노트";
            materialButton_patchNote.Type = MaterialSkin.Controls.MaterialButton.MaterialButtonType.Contained;
            materialButton_patchNote.UseAccentColor = false;
            materialButton_patchNote.UseVisualStyleBackColor = true;
            materialButton_patchNote.Click += materialButton_patchNote_Click;
            // 
            // label_version_latest
            // 
            label_version_latest.AutoSize = true;
            label_version_latest.Depth = 0;
            label_version_latest.Font = new Font("Noto Sans KR", 14F, FontStyle.Regular, GraphicsUnit.Pixel);
            label_version_latest.Location = new Point(219, 133);
            label_version_latest.MouseState = MaterialSkin.MouseState.HOVER;
            label_version_latest.Name = "label_version_latest";
            label_version_latest.Size = new Size(117, 18);
            label_version_latest.TabIndex = 14;
            label_version_latest.Text = "최신 버전 : 0.0.0.0";
            // 
            // label_version_current
            // 
            label_version_current.AutoSize = true;
            label_version_current.Depth = 0;
            label_version_current.Font = new Font("Noto Sans KR", 14F, FontStyle.Regular, GraphicsUnit.Pixel);
            label_version_current.Location = new Point(219, 100);
            label_version_current.MouseState = MaterialSkin.MouseState.HOVER;
            label_version_current.Name = "label_version_current";
            label_version_current.Size = new Size(117, 18);
            label_version_current.TabIndex = 13;
            label_version_current.Text = "현재 버전 : 0.0.0.0";
            // 
            // materialLabel1
            // 
            materialLabel1.AutoSize = true;
            materialLabel1.Depth = 0;
            materialLabel1.Font = new Font("Noto Sans KR", 34F, FontStyle.Bold, GraphicsUnit.Pixel);
            materialLabel1.FontType = MaterialSkin.MaterialSkinManager.fontType.H4;
            materialLabel1.Location = new Point(84, 18);
            materialLabel1.MouseState = MaterialSkin.MouseState.HOVER;
            materialLabel1.Name = "materialLabel1";
            materialLabel1.Size = new Size(231, 39);
            materialLabel1.TabIndex = 8;
            materialLabel1.Text = "GersangStation";
            // 
            // pictureBox3
            // 
            pictureBox3.Image = (Image)resources.GetObject("pictureBox3.Image");
            pictureBox3.Location = new Point(30, 14);
            pictureBox3.Name = "pictureBox3";
            pictureBox3.Size = new Size(48, 48);
            pictureBox3.SizeMode = PictureBoxSizeMode.Zoom;
            pictureBox3.TabIndex = 7;
            pictureBox3.TabStop = false;
            // 
            // materialButton_question_kakao
            // 
            materialButton_question_kakao.AutoSize = false;
            materialButton_question_kakao.AutoSizeMode = AutoSizeMode.GrowAndShrink;
            materialButton_question_kakao.Density = MaterialSkin.Controls.MaterialButton.MaterialButtonDensity.Default;
            materialButton_question_kakao.Depth = 0;
            materialButton_question_kakao.HighEmphasis = true;
            materialButton_question_kakao.Icon = (Image)resources.GetObject("materialButton_question_kakao.Icon");
            materialButton_question_kakao.Location = new Point(14, 99);
            materialButton_question_kakao.Margin = new Padding(4, 6, 4, 6);
            materialButton_question_kakao.MouseState = MaterialSkin.MouseState.HOVER;
            materialButton_question_kakao.Name = "materialButton_question_kakao";
            materialButton_question_kakao.NoAccentTextColor = Color.Empty;
            materialButton_question_kakao.Size = new Size(191, 36);
            materialButton_question_kakao.TabIndex = 0;
            materialButton_question_kakao.Text = "카카오톡 오픈채팅 문의";
            materialButton_question_kakao.Type = MaterialSkin.Controls.MaterialButton.MaterialButtonType.Contained;
            materialButton_question_kakao.UseAccentColor = false;
            materialButton_question_kakao.UseVisualStyleBackColor = true;
            materialButton_question_kakao.Click += materialButton_question_kakao_Click;
            // 
            // tabPage_sponsor
            // 
            tabPage_sponsor.BackColor = Color.White;
            tabPage_sponsor.Controls.Add(materialLabel3);
            tabPage_sponsor.Controls.Add(materialLabel2);
            tabPage_sponsor.Controls.Add(materialButton_sponsor);
            tabPage_sponsor.Controls.Add(materialListBox_sponsor);
            tabPage_sponsor.ImageKey = "donate.png";
            tabPage_sponsor.Location = new Point(4, 31);
            tabPage_sponsor.Name = "tabPage_sponsor";
            tabPage_sponsor.Size = new Size(398, 218);
            tabPage_sponsor.TabIndex = 5;
            tabPage_sponsor.Text = "후원";
            // 
            // materialLabel3
            // 
            materialLabel3.AutoSize = true;
            materialLabel3.Depth = 0;
            materialLabel3.Font = new Font("Noto Sans KR", 14F, FontStyle.Regular, GraphicsUnit.Pixel);
            materialLabel3.Location = new Point(41, 182);
            materialLabel3.MouseState = MaterialSkin.MouseState.HOVER;
            materialLabel3.Name = "materialLabel3";
            materialLabel3.Size = new Size(264, 18);
            materialLabel3.TabIndex = 39;
            materialLabel3.Text = "후원 목록은 확인되는대로 업데이트 중입니다";
            // 
            // materialLabel2
            // 
            materialLabel2.AutoSize = true;
            materialLabel2.Depth = 0;
            materialLabel2.Font = new Font("Noto Sans KR", 14F, FontStyle.Regular, GraphicsUnit.Pixel);
            materialLabel2.Location = new Point(11, 17);
            materialLabel2.MouseState = MaterialSkin.MouseState.HOVER;
            materialLabel2.Name = "materialLabel2";
            materialLabel2.Size = new Size(111, 18);
            materialLabel2.TabIndex = 38;
            materialLabel2.Text = "★ 후원해주신 분들";
            // 
            // materialButton_sponsor
            // 
            materialButton_sponsor.AutoSizeMode = AutoSizeMode.GrowAndShrink;
            materialButton_sponsor.Density = MaterialSkin.Controls.MaterialButton.MaterialButtonDensity.Default;
            materialButton_sponsor.Depth = 0;
            materialButton_sponsor.HighEmphasis = true;
            materialButton_sponsor.Icon = null;
            materialButton_sponsor.Location = new Point(133, 206);
            materialButton_sponsor.Margin = new Padding(4, 6, 4, 6);
            materialButton_sponsor.MouseState = MaterialSkin.MouseState.HOVER;
            materialButton_sponsor.Name = "materialButton_sponsor";
            materialButton_sponsor.NoAccentTextColor = Color.Empty;
            materialButton_sponsor.Size = new Size(75, 36);
            materialButton_sponsor.TabIndex = 37;
            materialButton_sponsor.Text = "후원하기";
            materialButton_sponsor.Type = MaterialSkin.Controls.MaterialButton.MaterialButtonType.Contained;
            materialButton_sponsor.UseAccentColor = false;
            materialButton_sponsor.UseVisualStyleBackColor = true;
            materialButton_sponsor.Click += materialButton_sponsor_Click;
            // 
            // materialListBox_sponsor
            // 
            materialListBox_sponsor.BackColor = Color.White;
            materialListBox_sponsor.BorderColor = Color.LightGray;
            materialListBox_sponsor.Depth = 0;
            materialListBox_sponsor.Font = new Font("Microsoft Sans Serif", 16F, FontStyle.Regular, GraphicsUnit.Pixel);
            materialListBox_sponsor.Location = new Point(11, 41);
            materialListBox_sponsor.MouseState = MaterialSkin.MouseState.HOVER;
            materialListBox_sponsor.Name = "materialListBox_sponsor";
            materialListBox_sponsor.SelectedIndex = -1;
            materialListBox_sponsor.SelectedItem = null;
            materialListBox_sponsor.Size = new Size(328, 132);
            materialListBox_sponsor.TabIndex = 32;
            // 
            // menuIconList
            // 
            menuIconList.ColorDepth = ColorDepth.Depth32Bit;
            menuIconList.ImageStream = (ImageListStreamer)resources.GetObject("menuIconList.ImageStream");
            menuIconList.TransparentColor = Color.Transparent;
            menuIconList.Images.SetKeyName(0, "outline_home_black_24dp.png");
            menuIconList.Images.SetKeyName(1, "extension.png");
            menuIconList.Images.SetKeyName(2, "outline_settings_black_24dp.png");
            menuIconList.Images.SetKeyName(3, "outline_help_outline_black_24dp.png");
            menuIconList.Images.SetKeyName(4, "donate.png");
            // 
            // folderBrowserDialog
            // 
            folderBrowserDialog.Description = "클라이언트 경로 선택";
            folderBrowserDialog.RootFolder = Environment.SpecialFolder.MyComputer;
            folderBrowserDialog.UseDescriptionForTitle = true;
            // 
            // toolTip1
            // 
            toolTip1.AutoPopDelay = 10000;
            toolTip1.InitialDelay = 300;
            toolTip1.IsBalloon = true;
            toolTip1.ReshowDelay = 100;
            toolTip1.ToolTipIcon = ToolTipIcon.Info;
            toolTip1.ToolTipTitle = "정보";
            // 
            // button_tray
            // 
            button_tray.BackColor = Color.FromArgb(38, 50, 56);
            button_tray.FlatAppearance.BorderSize = 0;
            button_tray.FlatStyle = FlatStyle.Flat;
            button_tray.Image = (Image)resources.GetObject("button_tray.Image");
            button_tray.Location = new Point(334, 0);
            button_tray.Name = "button_tray";
            button_tray.Size = new Size(26, 24);
            button_tray.TabIndex = 14;
            button_tray.TabStop = false;
            button_tray.UseVisualStyleBackColor = false;
            button_tray.Click += button_tray_Click;
            // 
            // notifyIcon1
            // 
            notifyIcon1.BalloonTipIcon = ToolTipIcon.Info;
            notifyIcon1.ContextMenuStrip = contextMenuStrip_tray;
            notifyIcon1.Icon = (Icon)resources.GetObject("notifyIcon1.Icon");
            notifyIcon1.Text = "거상 스테이션";
            notifyIcon1.DoubleClick += notifyIcon1_DoubleClick;
            // 
            // contextMenuStrip_tray
            // 
            contextMenuStrip_tray.ImageScalingSize = new Size(32, 32);
            contextMenuStrip_tray.Items.AddRange(new ToolStripItem[] { toolStripMenuItem_open, toolStripSeparator1, toolStripMenuItem_client_1, toolStripMenuItem_client_2, toolStripMenuItem_client_3, toolStripSeparator2, toolStripMenuItem_exit });
            contextMenuStrip_tray.Name = "contextMenuStrip_tray";
            contextMenuStrip_tray.Size = new Size(106, 126);
            contextMenuStrip_tray.ItemClicked += contextMenuStrip_tray_ItemClicked;
            // 
            // toolStripMenuItem_open
            // 
            toolStripMenuItem_open.Name = "toolStripMenuItem_open";
            toolStripMenuItem_open.Size = new Size(105, 22);
            toolStripMenuItem_open.Text = "열기";
            // 
            // toolStripSeparator1
            // 
            toolStripSeparator1.Name = "toolStripSeparator1";
            toolStripSeparator1.Size = new Size(102, 6);
            // 
            // toolStripMenuItem_client_1
            // 
            toolStripMenuItem_client_1.DropDownItems.AddRange(new ToolStripItem[] { toolStripMenuItem_start_1 });
            toolStripMenuItem_client_1.Name = "toolStripMenuItem_client_1";
            toolStripMenuItem_client_1.Size = new Size(105, 22);
            toolStripMenuItem_client_1.Text = "1클라";
            toolStripMenuItem_client_1.DropDownItemClicked += toolStripMenuItem_client_DropDownItemClicked;
            // 
            // toolStripMenuItem_start_1
            // 
            toolStripMenuItem_start_1.Name = "toolStripMenuItem_start_1";
            toolStripMenuItem_start_1.Size = new Size(122, 22);
            toolStripMenuItem_start_1.Text = "게임시작";
            // 
            // toolStripMenuItem_client_2
            // 
            toolStripMenuItem_client_2.DropDownItems.AddRange(new ToolStripItem[] { toolStripMenuItem_start_2 });
            toolStripMenuItem_client_2.Name = "toolStripMenuItem_client_2";
            toolStripMenuItem_client_2.Size = new Size(105, 22);
            toolStripMenuItem_client_2.Text = "2클라";
            toolStripMenuItem_client_2.DropDownItemClicked += toolStripMenuItem_client_DropDownItemClicked;
            // 
            // toolStripMenuItem_start_2
            // 
            toolStripMenuItem_start_2.Name = "toolStripMenuItem_start_2";
            toolStripMenuItem_start_2.Size = new Size(122, 22);
            toolStripMenuItem_start_2.Text = "게임시작";
            // 
            // toolStripMenuItem_client_3
            // 
            toolStripMenuItem_client_3.DropDownItems.AddRange(new ToolStripItem[] { toolStripMenuItem_start_3 });
            toolStripMenuItem_client_3.Name = "toolStripMenuItem_client_3";
            toolStripMenuItem_client_3.Size = new Size(105, 22);
            toolStripMenuItem_client_3.Text = "3클라";
            toolStripMenuItem_client_3.DropDownItemClicked += toolStripMenuItem_client_DropDownItemClicked;
            // 
            // toolStripMenuItem_start_3
            // 
            toolStripMenuItem_start_3.Name = "toolStripMenuItem_start_3";
            toolStripMenuItem_start_3.Size = new Size(122, 22);
            toolStripMenuItem_start_3.Text = "게임시작";
            // 
            // toolStripSeparator2
            // 
            toolStripSeparator2.Name = "toolStripSeparator2";
            toolStripSeparator2.Size = new Size(102, 6);
            // 
            // toolStripMenuItem_exit
            // 
            toolStripMenuItem_exit.Name = "toolStripMenuItem_exit";
            toolStripMenuItem_exit.Size = new Size(105, 22);
            toolStripMenuItem_exit.Text = "종료";
            // 
            // Form1
            // 
            AutoScaleDimensions = new SizeF(96F, 96F);
            AutoScaleMode = AutoScaleMode.Dpi;
            AutoScroll = true;
            ClientSize = new Size(412, 320);
            Controls.Add(button_tray);
            Controls.Add(materialTabControl1);
            DrawerShowIconsWhenHidden = true;
            DrawerTabControl = materialTabControl1;
            Icon = (Icon)resources.GetObject("$this.Icon");
            MaximizeBox = false;
            Name = "Form1";
            Sizable = false;
            StartPosition = FormStartPosition.CenterScreen;
            Tag = "408, 295";
            Text = "GersangStation Mini";
            Load += Form1_Load;
            VisibleChanged += Form1_VisibleChanged;
            Resize += Form1_Resize;
            materialTabControl1.ResumeLayout(false);
            tabPage_home.ResumeLayout(false);
            tabPage_home.PerformLayout();
            ((System.ComponentModel.ISupportInitialize)pictureBox2).EndInit();
            tableLayoutPanel_extensionRows.ResumeLayout(false);
            tableLayoutPanel_extensionRows.PerformLayout();
            tableLayoutPanel_extension.ResumeLayout(false);
            tableLayoutPanel_extension.PerformLayout();
            tabPage_extension.ResumeLayout(false);
            tabPage_extension.PerformLayout();
            flowLayoutPanel_settings.ResumeLayout(false);
            flowLayoutPanel_settings.PerformLayout();
            tableLayoutPanel_settings.ResumeLayout(false);
            tableLayoutPanel_settings.PerformLayout();
            tabPage_settings.ResumeLayout(false);
            tabPage_help.ResumeLayout(false);
            tabPage_help.PerformLayout();
            ((System.ComponentModel.ISupportInitialize)pictureBox3).EndInit();
            tabPage_sponsor.ResumeLayout(false);
            tabPage_sponsor.PerformLayout();
            contextMenuStrip_tray.ResumeLayout(false);
            ResumeLayout(false);
        }

        #endregion
        private MaterialSkin.Controls.MaterialTabControl materialTabControl1;
        private TabPage tabPage_home;
        private TabPage tabPage_settings;
        private LaunchButton button_start_1;
        private BrowserButton button_browser_3;
        private MaterialSkin.Controls.MaterialComboBox materialComboBox_account_3;
        private BrowserButton button_browser_2;
        private MaterialSkin.Controls.MaterialComboBox materialComboBox_account_2;
        private MaterialSkin.Controls.MaterialComboBox materialComboBox_account_1;
        private MaterialSkin.Controls.MaterialRadioButton radio_preset_4;
        private MaterialSkin.Controls.MaterialRadioButton radio_preset_3;
        private MaterialSkin.Controls.MaterialRadioButton radio_preset_2;
        private MaterialSkin.Controls.MaterialRadioButton radio_preset_1;
        private BrowserButton button_browser_1;
        private ImageList menuIconList;
        private MaterialSkin.Controls.MaterialButton materialButton_shortcut_1;
        private MaterialSkin.Controls.MaterialButton materialButton_shortcut_4;
        private MaterialSkin.Controls.MaterialButton materialButton_shortcut_3;
        private MaterialSkin.Controls.MaterialButton materialButton_shortcut_2;
        private FolderBrowserDialog folderBrowserDialog;
        private MaterialSkin.Controls.MaterialButton materialButton_debugging;
        private LaunchButton button_start_3;
        private LaunchButton button_start_2;
        private TabPage tabPage_help;
        private ToolTip toolTip1;
        private Button button_tray;
        private NotifyIcon notifyIcon1;
        private LinkLabel linkLabel_announcement;
        private PictureBox pictureBox2;
        private ContextMenuStrip contextMenuStrip_tray;
        private ToolStripMenuItem toolStripMenuItem_open;
        private ToolStripMenuItem toolStripMenuItem_client_1;
        private ToolStripMenuItem toolStripMenuItem_exit;
        private ToolStripSeparator toolStripSeparator1;
        private ToolStripSeparator toolStripSeparator2;
        private ToolStripMenuItem toolStripMenuItem_start_1;
        private ToolStripMenuItem toolStripMenuItem_client_2;
        private ToolStripMenuItem toolStripMenuItem_start_2;
        private ToolStripMenuItem toolStripMenuItem_client_3;
        private ToolStripMenuItem toolStripMenuItem_start_3;
        private TabPage tabPage_sponsor;
        private MaterialSkin.Controls.MaterialListBox materialListBox_sponsor;
        private MaterialSkin.Controls.MaterialButton materialButton_question_kakao;
        private MaterialSkin.Controls.MaterialLabel materialLabel1;
        private PictureBox pictureBox3;
        private LinkLabel linkLabel1;
        private MaterialSkin.Controls.MaterialButton materialButton_blog;
        private MaterialSkin.Controls.MaterialButton materialButton_gitHub;
        private MaterialSkin.Controls.MaterialButton materialButton_license;
        private MaterialSkin.Controls.MaterialButton materialButton_patchNote;
        private MaterialSkin.Controls.MaterialLabel label_version_latest;
        private MaterialSkin.Controls.MaterialLabel label_version_current;
        private MaterialSkin.Controls.MaterialButton materialButton_setting_client;
        private MaterialSkin.Controls.MaterialButton materialButton_setting_account;
        private MaterialSkin.Controls.MaterialButton materialButton_setting_shortcut;
        private MaterialSkin.Controls.MaterialButton materialButton_setting_startup;
        private TableLayoutPanel tableLayoutPanel_settings;
        private FlowLayoutPanel flowLayoutPanel_settings;
        private MaterialSkin.Controls.MaterialButton materialButton_sponsor;
        private MaterialSkin.Controls.MaterialLabel materialLabel3;
        private MaterialSkin.Controls.MaterialLabel materialLabel2;
        private TabPage tabPage_extension;
        private TableLayoutPanel tableLayoutPanel_extension;
        private TableLayoutPanel tableLayoutPanel_extensionRows;
        private MaterialSkin.Controls.MaterialCheckbox materialCheckbox_extension_mouseConfinement;
        private MaterialSkin.Controls.MaterialCheckbox materialCheckbox_extension_windowSwitch;
        private MaterialSkin.Controls.MaterialCheckbox materialCheckbox_extension_windowPlacement;
        private MaterialSkin.Controls.MaterialButton materialButton_extension_mouseConfinement;
        private MaterialSkin.Controls.MaterialButton materialButton_extension_windowSwitch;
        private MaterialSkin.Controls.MaterialButton materialButton_extension_windowPlacement;
        private ComboBox comboBox_selectServer;
    }
}
