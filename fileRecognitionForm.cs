using STTCore;
using CFG;
using System.Data.Common;
using System.Linq.Expressions;
namespace STTApp
{
    public class fileRecognitionForm : Form
    {
        // public string WhisperModelPath { get; private set; }
        public string originalText;


        private AppConfig _config;
        //private AudioPlayer _player;
        private readonly MainForm _form;

        public fileRecognitionForm(String transferedAudFilePath, MainForm form)
        {
            _form = form;
            try
            {
                _config = ConfigManager.Load();
            }
            catch (Exception ex)
            {
                MessageBox.Show($"КОНФИГ НЕ ЗАГРУЩИЛЯ: {ex.Message}");
            }
            var _currentAudFilePath = transferedAudFilePath;
            originalText = "Распознаваниие из файла";
            Text = originalText;
            StartPosition = FormStartPosition.CenterParent;
            Size = new Size(800, 300);
            //FormBorderStyle = FormBorderStyle.FixedDialog;


            var AudioFilePathBox = new TextBox
            {
                Text = _currentAudFilePath,
                Dock = DockStyle.Fill
            };

            var BrowseButton = new Button
            {
                Text = "Обзор...",
                Dock = DockStyle.Right,
                Width = 80
            };
            BrowseButton.Click += (s, e) =>
            {
                using var dialog = new OpenFileDialog
                {
                    Filter = "Audio files|*.mp3;*.m4a;*.wav",
                    InitialDirectory = _config.LastAudioDir
                };

                if (dialog.ShowDialog() == DialogResult.OK)
                {
                    AudioFilePathBox.Text = dialog.FileName;
                    _config.LastAudioDir = Path.GetDirectoryName(dialog.FileName);
                    _form._player.Load(dialog.FileName);
                    _form.trackBar.Maximum = (int)_form._player.TotalTime.TotalSeconds;
                    _form.trackBar.Value = 0;
                    ConfigManager.Save(_config);
                }
            };

            var FilePanel = new Panel
            {
                Dock = DockStyle.Top,
                Height = AudioFilePathBox.PreferredHeight // высота как у текстбокса
            };

            var FileGroup = new GroupBox
            {
                Text = "Путь к аудиофайлу",
                Dock = DockStyle.Top,
                Height = 80
            };

            var TranscripeButton = new Button
            {
                Text = "Распознать",
                Dock = DockStyle.Bottom,
                //Width = 80
                AutoSize = true
            };

            var progressBar1 = new ProgressBar
            {
                Minimum = 0,
                Maximum = 100,
                Dock = DockStyle.Bottom
            };

            TranscripeButton.Click += (s, e) =>
            {
                transcribe(AudioFilePathBox.Text, form, progressBar1);
            };

            var okBttn = new Button
            {
                AutoSize = true,
                Text = "Oк"
            };
            okBttn.Click += (s, e) =>
            {
                Close();
            };

            var okButtonPanel = new Panel
            {
                Dock = DockStyle.Bottom,
                AutoSize = true
            };

            okButtonPanel.Controls.Add(okBttn);

            FilePanel.Controls.Add(AudioFilePathBox);
            FilePanel.Controls.Add(BrowseButton);
            FileGroup.Controls.Add(FilePanel);
            Controls.Add(FileGroup);

            Controls.Add(okButtonPanel);

            Controls.Add(TranscripeButton);
            Controls.Add(progressBar1);
        }

        private async void transcribe(string filePath, MainForm _form, ProgressBar progressBar1)
        {
            if (_config.pipelineMode == 1) // если одиночный режим
            {
                using var recognizer = new FileRecognizer(_form, this, _config.WhisperModelPath);
                await recognizer.RecognizeFileAsyncOld(filePath, 1, progressBar1);
            }
            else if (_config.pipelineMode == 2) // если пакетный режим
            {
                for (var i = 1; i <= 2; i++) // цикл на две итерации (костыль, нужно поменять)
                {
                    if (i == 1)
                    {
                        Console.WriteLine($"step {i}, модель {_config.WhisperModelPath}");
                        using var recognizer = new FileRecognizer(_form, this, _config.WhisperModelPath);
                        await recognizer.RecognizeFileAsyncOld(filePath, i, progressBar1);
                    }
                    if (i == 2)
                    {
                        Console.WriteLine($"step {i}, модель {_config.SecondWhisperModelPath}");
                        using var recognizer = new FileRecognizer(_form, this, _config.SecondWhisperModelPath);
                        await recognizer.RecognizeFileAsyncOld(filePath, i, progressBar1);
                    }
                }
            }
        }


    }
}