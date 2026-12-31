using System;
using System.IO;
using System.Drawing;
using System.Windows.Forms;
using System.Diagnostics;
using System.Threading;

internal sealed class Profiles {
    public readonly string Live, Root, Saved;
    public Profiles(string launcher) {
        Live = Path.Combine(launcher, "pluginConfigs", "MappyAtlas");
        Root = Path.Combine(launcher, "MappyAtlasBackups");
        Saved = Path.Combine(Root, "Original");
    }
    public bool Testing { get { return Directory.Exists(Saved); } }
    public bool Ready { get { return File.Exists(Path.Combine(Live, "System.config.json")); } }
    static void Check(string path) {
        if ((File.GetAttributes(path) & FileAttributes.ReparsePoint) != 0)
            throw new IOException("Обнаружена ссылка вместо обычной папки или файла: " + path);
    }
    static void Copy(string from, string to) {
        Check(from);
        Directory.CreateDirectory(to);
        foreach (string file in Directory.GetFiles(from)) {
            Check(file);
            File.Copy(file, Path.Combine(to, Path.GetFileName(file)));
        }
        foreach (string folder in Directory.GetDirectories(from))
            Copy(folder, Path.Combine(to, Path.GetFileName(folder)));
    }
    string Archive(string kind) {
        return Path.Combine(Root, DateTime.Now.ToString("yyyy-MM-dd_HH-mm-ss-fff") + "_" + kind + "_" + Guid.NewGuid().ToString("N").Substring(0,6));
    }
    public void Start() {
        if (Testing || !Ready) throw new IOException("Нет исходных настроек или тест уже запущен.");
        Check(Live);
        Directory.CreateDirectory(Root);
        Check(Root);
        // Keep an independent snapshot even after the original is restored.
        Copy(Live, Archive("Backup"));
        Directory.Move(Live, Saved);
    }
    public void Restore() {
        if (!Testing || !File.Exists(Path.Combine(Saved, "System.config.json")))
            throw new IOException("Не найдена исходная конфигурация. Проверьте папку резервных копий.");
        Check(Root);
        Check(Saved);
        string test = Archive("Test");
        if (Directory.Exists(Live)) {
            Check(Live);
            Directory.Move(Live, test);
        }
        try { Directory.Move(Saved, Live); }
        catch {
            if (!Directory.Exists(Live) && Directory.Exists(test)) Directory.Move(test, Live);
            throw;
        }
    }
}

internal sealed class Switcher : Form {
    readonly Profiles profiles = new Profiles(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),"XIVLauncher"));
    readonly Label state = new Label(), help = new Label();
    readonly Button clean = new Button(), restore = new Button();
    readonly LinkLabel folder = new LinkLabel();
    public Switcher() {
        Text = "Mappy Atlas  •  Настройки";
        StartPosition = FormStartPosition.CenterScreen;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        Font = new Font("Segoe UI", 10);
        AutoScaleDimensions = new SizeF(96,96);
        AutoScaleMode = AutoScaleMode.Dpi;
        ClientSize = new Size(540,300);
        BackColor = Color.White;
        state.SetBounds(24,18,500,40);
        state.Font = new Font(Font.FontFamily,15,FontStyle.Bold);
        help.SetBounds(26,63,490,93);
        clean.SetBounds(26,164,235,48);
        restore.SetBounds(274,164,240,48);
        clean.Text = "Бэкап и чистый запуск";
        restore.Text = "Вернуть мои настройки";
        clean.Click += delegate { Run(false); };
        restore.Click += delegate { Run(true); };
        folder.Text = "Открыть папку резервных копий";
        folder.SetBounds(26,233,480,34);
        folder.Click += delegate {
            try { Process.Start("explorer.exe", "\"" + profiles.Root + "\""); }
            catch(Exception ex) { Error(ex); }
        };
        Controls.AddRange(new Control[]{state,help,clean,restore,folder});
        Activated += delegate { RefreshState(); };
        RefreshState();
    }
    void RefreshState() {
        bool test = profiles.Testing;
        state.Text = test ? "Тестовый режим" : profiles.Ready ? "Ваши настройки активны" : "Настройки не найдены";
        state.ForeColor = test ? Color.DarkOrange : Color.FromArgb(25,75,97);
        help.Text = test ? "Включите Mappy Atlas для проверки первого запуска. Перед возвратом отключите плагин. Тестовые файлы сохранятся отдельно, а исходные вернутся на место."
            : profiles.Ready ? "Отключите Mappy Atlas в /xlplugins или закройте игру. Создайте резервную копию первой кнопкой, затем включите плагин. Он запустится с настройками по умолчанию."
            : "Запустите Mappy Atlas и сохраните настройки. Ожидается файл System.config.json в папке XIVLauncher\\pluginConfigs\\MappyAtlas.";
        clean.Enabled = !test && profiles.Ready;
        restore.Enabled = test;
        folder.Enabled = Directory.Exists(profiles.Root);
    }
    void Error(Exception ex) { MessageBox.Show(this,ex.Message,Text,MessageBoxButtons.OK,MessageBoxIcon.Error); }
    void Run(bool restoring) {
        try {
            if ((Process.GetProcessesByName("ffxiv_dx11").Length != 0 || Process.GetProcessesByName("ffxiv").Length != 0)
                && MessageBox.Show(this,"Игра запущена. Отключите Mappy Atlas в /xlplugins, иначе он может перезаписать файлы. Плагин уже отключён?",Text,MessageBoxButtons.YesNo,MessageBoxIcon.Warning,MessageBoxDefaultButton.Button2) != DialogResult.Yes) return;
            if (restoring) profiles.Restore(); else profiles.Start();
            RefreshState();
            MessageBox.Show(this,restoring ? "Настройки восстановлены. Включите Mappy Atlas." : "Копия сохранена. Включите Mappy Atlas для чистого запуска.",Text);
        } catch(Exception ex) { Error(ex); }
        finally { RefreshState(); }
    }
    [STAThread] static void Main() {
        bool first;
        using (var guard = new Mutex(true, "Local\\MappyAtlasConfigSwitcher",out first)) {
            if (!first) { MessageBox.Show("Утилита уже открыта."); return; }
            Application.EnableVisualStyles();
            Application.Run(new Switcher());
        }
    }
}
