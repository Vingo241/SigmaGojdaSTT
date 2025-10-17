using CFG;
using Microsoft.VisualBasic;
using STTCore;
using System.Data;
using System.Text.Json;
namespace STTApp
{
    public class MainForm : Form
    {
        private readonly RichTextBox _richTextBox;

        private readonly Button _recordButton;
        
        private CheckBox hotKeyCheck;
        
        private MenuStrip _menuStrip;

        private VoskRecognizerWrapper _vosk;

        private WhisperRecognizerWrapper _whisper;

        private AppConfig _config;

        private AppConfig _defaultSetings;

        private int _iterationStartIndex = 0;

        private int _globalIterationStartIndex = 0;

        public string projectRoot = Path.GetFullPath(Path.Combine(AppDomain.CurrentDomain.BaseDirectory));

        private Keys currentOnOffhotkey;

        private string textFilePath;

        public string audioFilePath;

        public TrackBar trackBar;

        private List<resultWhisperStringClass> _recievedStringList;

        private resultWhisperStringClass previous; 

        private System.Windows.Forms.Timer _autoSaveTimer;

        public AudioPlayer _player;
        
        private int _lastTextLength = 0;

        public string currentTextFileExtention = "";

        public MainForm()
        {
            //определяем стандартные значения
            string _defaultvoskModelPath = Path.Combine(projectRoot, "models", "vosk-model-small-ru-0.22");
            string _defaultwhisperModelPath = Path.Combine(projectRoot, "models", "ggml-small.bin");
            bool _defaultisVulkanEnabled = false;
            int _defaultAutoSaveDelay = -1;
            currentOnOffhotkey = Keys.Shift;
            _defaultSetings = new AppConfig();
            _player = new AudioPlayer();

            //инитаем говнище, чтобы не было НУЛЕЙ
            previous = new resultWhisperStringClass();

            // Загружаем конфиг
            if (!File.Exists(Path.Combine(projectRoot, "config.json")))
            {
                MessageBox.Show("конфиг не найфден, создание нового конфига");
                _defaultSetings.VoskModelPath = _defaultvoskModelPath;
                _defaultSetings.WhisperModelPath = _defaultwhisperModelPath;
                _defaultSetings.AutoSaveDelay = _defaultAutoSaveDelay;

                ConfigManager.Save(_defaultSetings);
                MessageBox.Show("конфиг создан!");
            }
            _config = ConfigManager.Load();

            //таймер для автосейва текста в файл
            _autoSaveTimer = new System.Windows.Forms.Timer();
            
            if (_config.AutoSaveDelay == -1)
            {
                Console.WriteLine("автосохранения выключены");
            }
            else
            {
                Console.WriteLine($"интервал кстановлен на {_autoSaveTimer.Interval} мс");
                _autoSaveTimer.Interval = _config.AutoSaveDelay;
                _autoSaveTimer.Tick += async (s, e) => await SaveText();
                _autoSaveTimer.Start();
            }
            

            //основные параметры окна
            Text = "Sigma Gojda STT";
            StartPosition = FormStartPosition.CenterScreen;
            ClientSize = new Size(640, 480);

            // Создаём MenuStrip
            _menuStrip = new MenuStrip();
            _menuStrip.Dock = DockStyle.Top;
            _menuStrip.Width = 100;

            // === Меню "Файл" ===
            var fileMenu = new ToolStripMenuItem("Файл");
            var openTextFile = new ToolStripMenuItem("Открыть текстовый файл");
            var openAudioFile = new ToolStripMenuItem("Открыть аудиофайл");
            openTextFile.Click += (s, e) =>
            {
                using var dlg = new OpenFileDialog
                {
                    Title = "выбери мб тхт, я хз",
                    Filter = "Все файлы (*.*)|*.*",
                    InitialDirectory = _config.LastTxtDir
                };
                if (dlg.ShowDialog() == DialogResult.OK)
                {
                    textFilePath = dlg.FileName;
                    if (Path.GetExtension(textFilePath).Equals(".json", StringComparison.OrdinalIgnoreCase))
                    {
                        currentTextFileExtention = Path.GetExtension(textFilePath);
                        Console.WriteLine($"открыт джсон {Path.GetFileName(textFilePath)}");

                        var json = File.ReadAllText(textFilePath);
                        AppendTextFromFile(JsonSerializer.Deserialize<List<resultWhisperStringClass>>(json) ?? new List<resultWhisperStringClass>());
                        Console.WriteLine("жсон переписан в текстбокс");

                    }
                    else
                    {
                        _richTextBox?.AppendText(File.ReadAllText(textFilePath));
                        currentTextFileExtention = Path.GetExtension(textFilePath);

                        Console.WriteLine($"открыт тектовик {Path.GetFileName(textFilePath)}");
                    }
                    _config.LastTxtDir = Path.GetDirectoryName(dlg.FileName);
                    ConfigManager.Save(_config);
                }
            };



            // Выход
            var exitItem = new ToolStripMenuItem("Выход");
            exitItem.Click += (s, e) => Close();
            fileMenu.DropDownItems.Add(openTextFile);
            fileMenu.DropDownItems.Add(openAudioFile);
            fileMenu.DropDownItems.Add(new ToolStripSeparator()); // разделитель
            fileMenu.DropDownItems.Add(exitItem);

            // === Меню "Настройки" ===
            var settingsMenu = new ToolStripMenuItem("Настройки");
            settingsMenu.Click += (s, e) => OpenSettings();

            // === Меню "загрузка моделей" ===
            var LoadModelsMenu = new ToolStripMenuItem("Загрзить модели");
            LoadModelsMenu.Click += (s, e) => Loadmodels();

            // === Меню "Справка" ===
            var helpMenu = new ToolStripMenuItem("Справка");
            var aboutItem = new ToolStripMenuItem("О программе");
            aboutItem.Click += (s, e) => MessageBox.Show("Sigma Gojda STT v1.0\nАвтор: Lyaha1917");
            helpMenu.DropDownItems.Add(aboutItem);

            // Добавляем все корневые пункты в MenuStrip
            _menuStrip.Items.Add(fileMenu);
            _menuStrip.Items.Add(settingsMenu);
            _menuStrip.Items.Add(LoadModelsMenu);
            _menuStrip.Items.Add(helpMenu);


            // Нижняя панель с кнопкой вкл/выкл и переключалкой хоткеев
            var BottomPanel = new Panel
            {
                Dock = DockStyle.Bottom,
                Height = 40
            };

            hotKeyCheck = new CheckBox { Text = "Включить хоткеи", Dock = DockStyle.Right, AutoSize = true };

            _recordButton = new Button
            {
                Text = "Запись: выкл",
                Dock = DockStyle.Left,
                AutoSize = true
            };
            _recordButton.Click += async (_, __) => await ToggleRecording();
            BottomPanel.Controls.Add(_recordButton);
            BottomPanel.Controls.Add(hotKeyCheck);


            // Панель управления
            var upperMediaPanel = new Panel
            {
                Dock = DockStyle.Top,
                Height = 30
            };

            // Кнопка Play/Pause
            var playButton = new Button
            {
                Text = "▶",
                Dock = DockStyle.Left,
                Width = 30,
            };

            // Полоска воспроизведения
            var trackBar = new TrackBar
            {
                Dock = DockStyle.Fill,
                Minimum = 0,
                Maximum = 100,
                TickStyle = TickStyle.None
            };


            // обновление позиции
            _player.PositionChanged += pos =>
            {
                if (!trackBar.Capture)
                    trackBar.Value = (int)pos.TotalSeconds;
                if ((int)pos.TotalSeconds == (int)_player.TotalTime.TotalSeconds)
                {
                    _player.Pause();
                    playButton.Text = "▶";
                    //Console.WriteLine("конец воспроізведенія");
                }

                if (_player.IsPlaying)
                {
                    playButton.Text = "⏸";
                }
                else
                {
                    playButton.Text = "▶";
                }


                var current = _recievedStringList?.FirstOrDefault(s => s.start <= pos && pos < s.end);
                if (current != null)
                {
                    if (current.endIndex > previous.endIndex || current.endIndex < previous.endIndex)
                    {
                        _richTextBox.Select(previous.startIndex, previous.endIndex - previous.startIndex);
                        _richTextBox.SelectionBackColor = Color.White;
                    }

                    _richTextBox.Select(current.startIndex, current.endIndex - current.startIndex);
                    _richTextBox.SelectionBackColor = Color.Yellow;
                    Console.WriteLine($"on player change, curr seg: {current.startIndex} - {current.endIndex}");
                    previous = current;
                }
                
                
                //Console.WriteLine($"current seconds: {(int)pos.TotalSeconds}");
            };

            // перемотка
            trackBar.Scroll += (s, e) =>
            {
                try
                {
                    _player.ChangeOnTrackBar(TimeSpan.FromSeconds(trackBar.Value));
                }
                catch (Exception ex)
                {
                    Console.WriteLine($"Что-то пошло не так при изменении трекбара: {ex.Message}");
                }

            };



            // кнопка Play/Pause
            playButton.Click += (s, e) =>
            {
                try
                {
                    if (_player.IsPlaying)
                    {
                        _player.Pause();
                    }
                    else
                    {
                        _player.Play();
                    }
                }
                catch (Exception ex)
                {
                    Console.WriteLine($"произошла фатальная неприятность при нажатии на кнопку плеера: {ex}");
                }
                
            };

            _player.PlaybackPaused += () =>
            {
                playButton.Text = "▶";
                Console.WriteLine("playing stoped");
            };

            openAudioFile.Click += (s, e) =>
            {
                using var dialog = new OpenFileDialog
                {
                    Title = "Выберите аудиофайл",
                    Filter = "Audio files|*.mp3;*.m4a;*.wav",
                    InitialDirectory = _config.LastAudioDir
                };

                if (dialog.ShowDialog() == DialogResult.OK)
                {
                    using var filerecogn = new fileRecognitionForm(dialog.FileName, this);
                    _config.LastAudioDir = Path.GetDirectoryName(dialog.FileName);
                    ConfigManager.Save(_config);
                    _player.Load(dialog.FileName);
                    syncPlayerWithTrackbar(trackBar);
                    //trackBar.Maximum = (int)_player.TotalTime.TotalSeconds;
                    //trackBar.Value = 0;
                    filerecogn.ShowDialog(this);
                }
            };

            // Добавляем контролы в панель
            upperMediaPanel.Controls.Add(trackBar);
            upperMediaPanel.Controls.Add(playButton);

            //основное поле для ввода
            _richTextBox = new RichTextBox
            {
                Multiline = true,
                ScrollBars = RichTextBoxScrollBars.Vertical,
                WordWrap = true,
                Font = new Font("Segoe UI", 10f),
                Dock = DockStyle.Fill,
                ReadOnly = false,
                DetectUrls = false 
            };


            //изменение текста
            _richTextBox.TextChanged += (s, e) =>
            {
                int newLength = _richTextBox.TextLength;
                int delta = newLength - _lastTextLength; // + если вставка, - если удаление
                int changePos = _richTextBox.SelectionStart;      // позиция курсора после изменения
                try
                {
                    if (delta != 0 && _recievedStringList != null)
                    {
                        foreach (var seg in _recievedStringList)
                        {
                            // если сегмент начинается после места изменения — сдвигаем
                            if (seg.startIndex >= changePos)
                            {
                                seg.startIndex += delta;
                                seg.endIndex += delta;
                            }
                            // если изменение произошло внутри сегмента — двигаем только endIndex
                            else if (seg.startIndex < changePos && seg.endIndex >= changePos)
                            {
                                seg.endIndex += delta;

                                int length = seg.endIndex - seg.startIndex;
                                if (length > 0 && seg.startIndex + length <= _richTextBox.TextLength)
                                {
                                    seg.text = _richTextBox.Text.Substring(seg.startIndex, length);
                                    //Console.WriteLine($"on text changed, text: {seg.text} field: {seg.startIndex} - {seg.endIndex}");
                                }
                            }

                        }
                    }
                }
                catch (Exception ex)
                {
                    Console.WriteLine($"Ошибка при работе с сегментами: {ex.Message}");
                }
                _lastTextLength = newLength;
                //Console.WriteLine("text changed!");
            };

            //привязка всех контролов к окну
            Controls.Add(_richTextBox);
            Controls.Add(upperMediaPanel);
            Controls.Add(_menuStrip);
            Controls.Add(BottomPanel);

            //настройка тултипа
            var toolTip = new ToolTip
            {
                AutoPopDelay = 10000,   // сколько мс показывать
                InitialDelay = 500,    // задержка перед показом
                ReshowDelay = 200,     // задержка перед повторным показом
                ShowAlways = true      // показывать даже если форма неактивна
            };
            toolTip.SetToolTip(hotKeyCheck, $"Если включено, клавиша {currentOnOffhotkey} будет \nпереключать запись");

            //подписка на функцию
            this.KeyPreview = true;
            this.KeyDown += MainForm_KeyDown;
        }

        public void syncPlayerWithTrackbar(TrackBar recievedtrackBar)
        {
            trackBar = recievedtrackBar;
            trackBar.Maximum = (int)_player.TotalTime.TotalSeconds;
            trackBar.Value = 0;
        }

        private void MainForm_KeyDown(object sender, KeyEventArgs e)
        {
            if (Control.ModifierKeys == currentOnOffhotkey && hotKeyCheck.Checked)
            {
                ToggleRecording();
                e.Handled = true;
            }

            if (e.Modifiers == Keys.Alt && e.KeyCode == Keys.X)
            {
                if (_player.IsPlaying)
                {
                    _player.Pause();
                    //playButton.Text = "▶";
                }
                else
                {
                    _player.Play();
                    //playButton.Text = "⏸";
                }
                e.Handled = true;
            }

            if (e.Modifiers == Keys.Control && e.KeyCode == Keys.S)
            {
                SaveText();
                e.Handled = true;
            }

            if (e.Modifiers == Keys.Control && e.KeyCode == Keys.F)
            {
                Console.WriteLine($"позиция курсора: {_richTextBox.SelectionStart}");
            }
        }


        public void Loadmodels()
        {
            _vosk?.Dispose();
            _whisper?.Dispose();

            _vosk = null;
            _whisper = null;
            try
            {
                _config = ConfigManager.Load();
                _vosk = new VoskRecognizerWrapper(this, _config.VoskModelPath);
                _whisper = new WhisperRecognizerWrapper(this, _config.WhisperModelPath);

                MessageBox.Show($"модели загружены, по следующим путям:\nvosk: {_config.VoskModelPath}\nwhisper: {_config.WhisperModelPath}");
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Ошибка при загрузке моделей: {ex.Message}");
            }

        }
        private async Task ToggleRecording()
        {
            if (_whisper != null && _vosk != null)
            {
                if (_vosk.IsRecording)
                {
                    _recordButton.Text = "Запись: выкл";
                    _vosk.StopRecording();
                    await _whisper.StopRecordingAsync();
                }
                else
                {


                    _vosk.StartRecording();
                    _whisper.StartRecording();
                    _recordButton.Text = "Запись: вкл";
                    _iterationStartIndex = _richTextBox.TextLength;
                    _globalIterationStartIndex = _richTextBox.TextLength;
                }
            }
            else
            {
                MessageBox.Show("Модели не загружены");
            }
        }

        public async Task AppendTextVosk(string text, bool isResult)
        {
            _richTextBox.SelectionStart = _iterationStartIndex;
            _richTextBox.SelectionLength = _richTextBox.TextLength - _iterationStartIndex;
            _richTextBox.SelectedText = "";



            _richTextBox.AppendText(text);
            //Console.WriteLine($"[Написан текст]: {text}");

            if (isResult)
            {

                _richTextBox.AppendText(" ");
                _iterationStartIndex = _richTextBox.TextLength;
                //Console.WriteLine($"[обычный финал], старт теперь с: {_iterationStartIndex}");
            }

        }

        public void AppendTextWhisper(string text)
        {
            _richTextBox.SelectionStart = _globalIterationStartIndex;
            _richTextBox.SelectionLength = _richTextBox.TextLength - _globalIterationStartIndex;
            _richTextBox.SelectedText = "";
            _richTextBox.AppendText(text);
            _richTextBox.SelectionStart = _richTextBox.TextLength;
            _richTextBox.SelectionLength = 0;
            _richTextBox.Focus();
        }

        //Color onAppendTextColor = result.Probability > 0.8 ? Color.Black : result.Probability > 0.5 ? Color.DarkOrange : Color.Red;
        public void AppendTextFromFile(List<resultWhisperStringClass> recievedStringList)
        {
            _recievedStringList = recievedStringList;
            foreach (var recievedWhisperString in _recievedStringList)
            {
                recievedWhisperString.startIndex = _richTextBox.TextLength;
                Color onAppendTextColor = GetProbabilityColor(recievedWhisperString.prob);
                AppendColoredText(recievedWhisperString.text, onAppendTextColor);
                recievedWhisperString.endIndex = _richTextBox.TextLength;
            }
            //SetTextStyle(_richTextBox, 0, 5, FontStyle.Regular, null, 14f);
        }

        Color GetProbabilityColor(float confidence)
        {
            var mult = 0.8;
            if (confidence <= 0.60f) return Color.FromArgb(220, 20, 60);      // Красный
            if (confidence <= 0.75f) return Color.FromArgb((int)(255*mult), (int)(140*mult), 0);      // Оранжевый
            if (confidence <= 0.85f) return Color.FromArgb((int)(255*mult), (int)(215*mult), 0);      // Золотистый
            //if (confidence <= 0.95f) return Color.FromArgb(0, 191, 165);    // Бирюза
            return Color.FromArgb(34, 139, 34);                               // Зелёный
        }

        public void SetTextStyle(RichTextBox box, int start, int length, FontStyle style, Color? color = null, float? size = null)
        {
            box.Select(start, length);

            // Берём текущий шрифт и создаём новый с нужным стилем/размером
            Font currentFont = box.SelectionFont ?? box.Font;
            float newSize = size ?? currentFont.Size;
            Font newFont = new Font(currentFont, style);

            box.SelectionFont = new Font(currentFont.FontFamily, newSize, style);

            if (color.HasValue)
                box.SelectionColor = color.Value;

            box.SelectionLength = 0; // снимаем выделение
        }


        public void AppendColoredText(string text, Color color)
        {
            _richTextBox.SelectionStart = _richTextBox.TextLength;
            _richTextBox.SelectionLength = 0;
            _richTextBox.SelectionColor = color;
            _richTextBox.AppendText(text);
            _richTextBox.SelectionColor = _richTextBox.ForeColor;
        }


        private void OpenSettings()


        {
            // Передаём текущие пути в конструктор
            using var settings = new SettingsForm();

            if (settings.ShowDialog(this) == DialogResult.OK)
            {
                //заглушка, без неё почму-то настройки тупо не открываются
            }
        }


        private async Task SaveText()
        {
            try
            {
                if (textFilePath != null)
                {
                    Console.WriteLine($"current txt file extention is {currentTextFileExtention}");
                    if (currentTextFileExtention.Equals(".json", StringComparison.OrdinalIgnoreCase))
                    {
                        var json = JsonSerializer.Serialize(_recievedStringList, new JsonSerializerOptions { WriteIndented = true });
                        await File.WriteAllTextAsync(textFilePath, json);
                        Console.WriteLine($"сохранение жсон-файла транскрибции {textFilePath}");
                    }
                    else
                    {
                        await File.WriteAllTextAsync(textFilePath, _richTextBox.Text);
                        Console.WriteLine($"сохранение обычного файла транскрибции {textFilePath}");
                    }

                }
            }
            catch (Exception ex)
            {
                // Можно залогировать или показать в статусбаре
                Console.WriteLine($"Ошибка автосейва: {ex.Message}");
            }
        }
    }


}
