using System;
using System.Drawing;
using System.Windows.Forms;
using CFG;
using Microsoft.VisualBasic;
namespace STTApp
{
    public class SettingsForm : Form
    {
        public int CurrentPipelineMode;
        private TextBox _voskPathBox;
        private TextBox _whisperPathBox;
        private TextBox _whisperPathBox2;
        private AppConfig _config;
        private TextBox _autosaveDelayBox;
        public SettingsForm()
        {
            // инициализация, для избегания НУЛЕЙ
            var currentVoskPath = "";
            var currentWhisperPath = "";
            var currentWhisperPath2 = "";
            var currentDelay = "";
            var CurrentPipelineMode = 0;

            // загрузка значений из конфига 
            _config = ConfigManager.Load();
            currentVoskPath = _config.VoskModelPath;
            currentWhisperPath2 = _config.SecondWhisperModelPath;
            currentWhisperPath = _config.WhisperModelPath;
            currentDelay = _config.AutoSaveDelay.ToString();
            CurrentPipelineMode = _config.pipelineMode;

            // создание самого окна
            Text = "Настройки моделей";
            StartPosition = FormStartPosition.CenterParent;
            Size = new Size(500, 400);
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;


            // подсказки
            var toolTip = new ToolTip
            {
                AutoPopDelay = 10000,   // сколько мс показывать
                InitialDelay = 500,    // задержка перед показом
                ReshowDelay = 200,     // задержка перед повторным показом
                ShowAlways = true      // показывать даже если форма неактивна
            };

            // === GroupBox для Vosk ===
            var voskGroup = new GroupBox
            {
                Text = "Vosk",
                Dock = DockStyle.Top,
                Height = 80
            };

            _voskPathBox = new TextBox
            {
                Text = currentVoskPath,
                Dock = DockStyle.Fill
            };


            var voskBrowseButton = new Button
            {
                Text = "Обзор...",
                Dock = DockStyle.Right,
                Width = 80
            };

            voskBrowseButton.Height = _voskPathBox.PreferredHeight;
            voskBrowseButton.Click += (s, e) =>
            {
                using var dlg = new FolderBrowserDialog
                {
                    Description = "Выберите папку с моделью Vosk",
                    InitialDirectory = currentVoskPath
                };
                if (dlg.ShowDialog() == DialogResult.OK)
                    _voskPathBox.Text = dlg.SelectedPath;
            };

            var voskPanel = new Panel
            {
                Dock = DockStyle.Top,
                Height = _voskPathBox.PreferredHeight
            };


            voskPanel.Controls.Add(_voskPathBox);
            voskPanel.Controls.Add(voskBrowseButton);
            voskGroup.Controls.Add(voskPanel);

            // === GroupBox для Whisper ===
            var whisperGroup = new GroupBox
            {
                Text = "Whisper",
                Dock = DockStyle.Top,
                Height = 150
            };

            _whisperPathBox = new TextBox
            {
                Text = currentWhisperPath,
                Dock = DockStyle.Fill,
            };

            _whisperPathBox2 = new TextBox
            {
                Text = currentWhisperPath2,
                Dock = DockStyle.Fill
            };
            toolTip.SetToolTip(_whisperPathBox2, "пока в разработке, ни на что не влияет");

            var whisperBrowseButton = new Button
            {
                Text = "Обзор...",
                Dock = DockStyle.Right,
                Width = 80
            };

            var whisperBrowseButton2 = new Button
            {
                Text = "Обзор...",
                Dock = DockStyle.Right,
                Width = 80
            };


            var whisperPanel = new Panel
            {
                Dock = DockStyle.Top,
                Height = _whisperPathBox.PreferredHeight
            };

            var whisperPanel2 = new Panel
            {
                Dock = DockStyle.Top,
                Height = _whisperPathBox2.PreferredHeight
            };

            var whisperLabel = new Label
            {
                Text = $"Основная модель: {Path.GetFileName(_whisperPathBox.Text)}",
                AutoSize = true,
                Dock = DockStyle.Top
            };
            
            if (File.Exists(_whisperPathBox.Text))
                whisperLabel.Text = $"Основная модель: {Path.GetFileName(_whisperPathBox.Text)}";
            else
                whisperLabel.Text = $"Основная модель: {Path.GetFileName(_whisperPathBox.Text)}  [Файл не существует]";

            var whisperLabel2 = new Label
            {
                Text = $"Вторая модель: {Path.GetFileName(_whisperPathBox2.Text)}",
                AutoSize = true,
                Dock = DockStyle.Top
            };

                if (File.Exists(_whisperPathBox2.Text))
                    whisperLabel2.Text = $"Вторая модель: {Path.GetFileName(_whisperPathBox2.Text)}";
                else
                    whisperLabel2.Text = $"Вторая модель: {Path.GetFileName(_whisperPathBox2.Text)}  [Файл не существует]";

            var emptyPanel = new Panel
            {
                Dock = DockStyle.Top,
                Height = 20
            };

            whisperPanel.Controls.Add(_whisperPathBox);
            whisperPanel.Controls.Add(whisperBrowseButton);

            whisperPanel2.Controls.Add(_whisperPathBox2);
            whisperPanel2.Controls.Add(whisperBrowseButton2);

            whisperGroup.Controls.Add(whisperPanel2);
            whisperGroup.Controls.Add(whisperLabel2);
            whisperGroup.Controls.Add(emptyPanel);
            whisperGroup.Controls.Add(whisperPanel);
            whisperGroup.Controls.Add(whisperLabel);



            //АВТОСЕЙВ----------------------------
            _autosaveDelayBox = new TextBox
            {
                Text = currentDelay,
                Dock = DockStyle.Left
            };
            toolTip.SetToolTip(_autosaveDelayBox, "Время в миллисекундах, за которое будет происходить\nперезаписывание текста в открытый текстовый файл\n значение -1 отключает эту функцию");
            var _autosaveDelayDescription = new Label
            {
                Text = "Интервал автосохранения",
                Dock = DockStyle.Left,
                AutoSize = true
            };
            toolTip.SetToolTip(_autosaveDelayDescription, "Время в миллисекундах, за которое будет происходить\nперезаписывание текста в открытый текстовый файл\n значение -1 отключает эту функцию");

            var _autosaveDelayPanel = new Panel
            {
                Dock = DockStyle.Bottom,
                Height = _autosaveDelayBox.PreferredHeight
            };

            _autosaveDelayPanel.Controls.Add(_autosaveDelayBox);
            _autosaveDelayPanel.Controls.Add(_autosaveDelayDescription);

            // Выбор режима --------------------------
            var _mode1radio = new RadioButton
            {
                Dock = DockStyle.Left,
                Text = "Одиночный",
                AutoSize = true
            };
            if (CurrentPipelineMode == 1)
            {
                _mode1radio.Checked = true;
                whisperLabel.Font = new Font("Segoe UI", 9, FontStyle.Bold);
            }

            var _mode2radio = new RadioButton
            {
                Dock = DockStyle.Left,
                Text = "Пакетный",
                AutoSize = true
            };

            if (CurrentPipelineMode == 2)
            {
                _mode2radio.Checked = true;
                whisperLabel.Font = new Font("Segoe UI", 9, FontStyle.Bold);
                whisperLabel2.Font = new Font("Segoe UI", 9, FontStyle.Bold);
            }


            var _modePanel = new Panel
            {
                Dock = DockStyle.Bottom,
                Height = _mode1radio.PreferredSize.Height
            };

            var _modeGroup = new GroupBox
            {
                Text = "Выбор режима",
                Dock = DockStyle.Bottom,
                Height = 50
            };
            toolTip.SetToolTip(_modeGroup, "В одиночном режиме транскрипцию производит одна модель\nВ пакетном - две, последовательно");

            _modePanel.Controls.Add(_mode1radio);
            _modePanel.Controls.Add(_mode2radio);
            _modeGroup.Controls.Add(_modePanel);


            // === Панель с кнопками ===
            var buttonPanel = new FlowLayoutPanel
            {
                Dock = DockStyle.Bottom,
                FlowDirection = FlowDirection.RightToLeft,
                Height = 40,
                Padding = new Padding(5)
            };

            var applyButton = new Button
            {
                Text = "Применить ",
                DialogResult = DialogResult.OK,
                AutoSize = true
            };
            var cancelButton = new Button
            {
                Text = "Отмена",
                DialogResult = DialogResult.Cancel,
                AutoSize = true
            };

            buttonPanel.Controls.Add(applyButton);
            buttonPanel.Controls.Add(cancelButton);

            // === Добавляем всё на форму ===
            Controls.Add(_autosaveDelayPanel);
            Controls.Add(_modeGroup);
            Controls.Add(buttonPanel);
            Controls.Add(whisperGroup);
            Controls.Add(voskGroup);

            // Обработчики ================================

            applyButton.Click += (s, e) =>
            {
                // вдудониваем в конфиг новые значения
                _config.VoskModelPath = _voskPathBox.Text;
                _config.WhisperModelPath = _whisperPathBox.Text;
                _config.SecondWhisperModelPath = _whisperPathBox2.Text;
                _config.AutoSaveDelay = ReadIntFromTxtBox();
                if (_mode1radio.Checked)
                    _config.pipelineMode = 1;
                else if (_mode2radio.Checked)
                    _config.pipelineMode = 2;
                ConfigManager.Save(_config);
                DialogResult = DialogResult.OK;
                Close();
            };

            whisperBrowseButton.Click += (s, e) =>
            {
                using var dlg = new OpenFileDialog
                {
                    Title = "Выберите файл модели Whisper",
                    Filter = "Whisper model (*.bin)|*.bin|Все файлы (*.*)|*.*",
                    InitialDirectory = Path.GetDirectoryName(currentWhisperPath)
                };
                if (dlg.ShowDialog() == DialogResult.OK)
                    _whisperPathBox.Text = dlg.FileName;
            };


            whisperBrowseButton2.Click += (s, e) =>
            {
                using var dlg = new OpenFileDialog
                {
                    Title = "Выберите файл модели Whisper",
                    Filter = "Whisper model (*.bin)|*.bin|Все файлы (*.*)|*.*",
                    InitialDirectory = Path.GetDirectoryName(currentWhisperPath)
                };
                if (dlg.ShowDialog() == DialogResult.OK)
                    _whisperPathBox2.Text = dlg.FileName;
            };

            _whisperPathBox.TextChanged += (s, e) =>
            {
                if (File.Exists(_whisperPathBox.Text))
                    whisperLabel.Text = $"Основная модель: {Path.GetFileName(_whisperPathBox.Text)}";
                else
                    whisperLabel.Text = $"Основная модель: {Path.GetFileName(_whisperPathBox.Text)}  [Файл не существует]";
            };

            _whisperPathBox2.TextChanged += (s, e) =>
            {
                if (File.Exists(_whisperPathBox2.Text))
                    whisperLabel2.Text = $"Вторая модель: {Path.GetFileName(_whisperPathBox2.Text)}";
                else
                    whisperLabel2.Text = $"Вторая модель: {Path.GetFileName(_whisperPathBox2.Text)}  [Файл не существует]";
            };


            _mode1radio.CheckedChanged += (s, e) =>
            {
                if (_mode1radio.Checked)
                {
                    whisperLabel.Font = new Font("Segoe UI", 9, FontStyle.Bold);
                    whisperLabel2.Font = new Font("Segoe UI", 9);
                    // Console.WriteLine(whisperLabel.Font);
                }
            };

            _mode2radio.CheckedChanged += (s, e) =>
            {
                if (_mode2radio.Checked)
                {
                    whisperLabel2.Font = new Font("Segoe UI", 9, FontStyle.Bold);
                    whisperLabel.Font = new Font("Segoe UI", 9, FontStyle.Bold);
                    // Console.WriteLine(whisperLabel.Font);
                }
            };


            cancelButton.Click += (s, e) =>
            {
                DialogResult = DialogResult.Cancel;
                Close();
            };



            

            this.Shown += (s, e) =>
            {
                this.ActiveControl = null; // или, например, applyButton
            };
        }

        private int ReadIntFromTxtBox()
        {
            if (int.TryParse(_autosaveDelayBox.Text, out int value))
            {
                return value;
            }
            else
            {
                MessageBox.Show("Введите корректное число!");
                return 0;
            }
        }




    }
}
