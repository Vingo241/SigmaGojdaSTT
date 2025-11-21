using NAudio.Wave;
using Vosk;
using System.Text.Json;
using Whisper.net;
using STTApp;
using Microsoft.ML.OnnxRuntime;
using Microsoft.ML.OnnxRuntime.Tensors;
using Whisper.net.LibraryLoader;
using System.Runtime.CompilerServices;
namespace STTCore
{
    // Обёртка над Vosk
    public class VoskRecognizerWrapper : IDisposable
    {
        private readonly MainForm _form;
        private readonly string _modelPath;
        private Model? _model;
        private VoskRecognizer? _recognizer;
        private WaveInEvent? _waveIn;

        public bool IsRecording { get; private set; }

        private readonly object _lock = new();

        public VoskRecognizerWrapper(MainForm form, string modelPath)
        {
            _form = form;
            _modelPath = modelPath;
            Vosk.Vosk.SetLogLevel(0);
            _model = new Model(_modelPath);
        }

        public void StartRecording()
        {
            if (_model == null) return;

            _recognizer = new VoskRecognizer(_model, 16000.0f);
            _recognizer.SetMaxAlternatives(0);
            _recognizer.SetWords(true);

            _waveIn = new WaveInEvent
            {
                DeviceNumber = 0,
                WaveFormat = new WaveFormat(16000, 1)
            };
            _waveIn.DataAvailable += OnDataAvailable;
            _waveIn.StartRecording();

            IsRecording = true;
            //_form.AppendTextSafe("🎙️ Запись начата...");
        }

        public void StopRecording()
        {
            if (_waveIn != null)
            {
                _waveIn.DataAvailable -= OnDataAvailable;
                _waveIn.StopRecording();

                // Ждём, пока поток записи завершится
                _waveIn.Dispose();
                _waveIn = null;
            }

            lock (_lock)
            {
                _recognizer?.Dispose();
                _recognizer = null;
            }

            IsRecording = false;
        }

        private void OnDataAvailable(object? sender, WaveInEventArgs e)
        {
            lock (_lock)
            {
                if (_recognizer == null) return;

                if (_recognizer.AcceptWaveform(e.Buffer, e.BytesRecorded))
                {
                    var result = _recognizer.Result();
                    var text = ExtractText(result);
                    if (!string.IsNullOrWhiteSpace(text))
                        _form.AppendTextVosk(text, true);
                }
                else
                {
                    var partial = _recognizer.PartialResult();
                    var text = ExtractText(partial);
                    if (!string.IsNullOrWhiteSpace(text))
                        _form.AppendTextVosk(text, false);
                }
            }
        }

        private string ExtractText(string json)
        {
            using var doc = JsonDocument.Parse(json);
            if (doc.RootElement.TryGetProperty("text", out var textElement))
                return textElement.GetString();
            if (doc.RootElement.TryGetProperty("partial", out var partialElement))
                return partialElement.GetString();
            return "";
        }

        public void Dispose()
        {
            StopRecording(); // гарантированно останавливаем
            lock (_lock)
            {
                _model?.Dispose();
                _model = null;
            }
        }

    }

    public class WhisperRecognizerWrapper : IDisposable
    {
        private readonly MainForm _form;
        private readonly string _modelPath;

        // private readonly bool _isCudanNeeded;
        private WhisperProcessor _processor;
        private WaveInEvent _waveIn;
        private MemoryStream _audioStream;
        private string _resultString = "";

        public bool IsRecording { get; private set; }

        public WhisperRecognizerWrapper(MainForm form, string modelPath)
        {
            _form = form;
            _modelPath = modelPath;
            var factory = WhisperFactory.FromPath(_modelPath);
            var builder = factory.CreateBuilder()
                .WithLanguage("ru");
            _processor = builder.Build();
        }

        public void StartRecording()
        {
            _audioStream = new MemoryStream();
            _waveIn = new WaveInEvent
            {
                DeviceNumber = 0,
                WaveFormat = new WaveFormat(16000, 1)
            };
            _waveIn.DataAvailable += (s, e) =>
            {
                _audioStream.Write(e.Buffer, 0, e.BytesRecorded);
            };
            _waveIn.StartRecording();
            IsRecording = true;
        }

        public async Task StopRecordingAsync()
        {
            if (!IsRecording) return;
            _waveIn?.StopRecording();
            _waveIn?.Dispose();
            _waveIn = null;
            _audioStream.Position = 0;

            var wavStream = new MemoryStream();
            var wrapper = new NonClosingStreamWrapper(wavStream);
            using (var writer = new WaveFileWriter(wrapper, new WaveFormat(16000, 1)))
            {
                _audioStream.CopyTo(writer);
            }
            wavStream.Position = 0;

            await foreach (var result in _processor.ProcessAsync(wavStream))
            {
                _resultString += result.Text;
            }
            _form.AppendTextWhisper(_resultString);
            _resultString = "";
            IsRecording = false;
        }

        public void Dispose()
        {
            _processor?.Dispose();
            _processor = null;
        }
    }

    public class NonClosingStreamWrapper : Stream
    {
        private readonly Stream _inner;
        public NonClosingStreamWrapper(Stream inner) => _inner = inner;

        public override bool CanRead => _inner.CanRead;
        public override bool CanSeek => _inner.CanSeek;
        public override bool CanWrite => _inner.CanWrite;
        public override long Length => _inner.Length;
        public override long Position { get => _inner.Position; set => _inner.Position = value; }
        public override void Flush() => _inner.Flush();
        public override int Read(byte[] buffer, int offset, int count) => _inner.Read(buffer, offset, count);
        public override long Seek(long offset, SeekOrigin origin) => _inner.Seek(offset, origin);
        public override void SetLength(long value) => _inner.SetLength(value);
        public override void Write(byte[] buffer, int offset, int count) => _inner.Write(buffer, offset, count);
        protected override void Dispose(bool disposing) { /* не закрываем _inner */ }
    }

    public class resultWhisperStringClass
    {
        public string text { get; set; } = "";
        public float prob { get; set; } = 0.0f;
        
        public TimeSpan start { get; set; }
        public TimeSpan end { get; set; }

        public int startIndex { get; set; }
        public int endIndex { get; set; }
    }

    public class FileRecognizer : IDisposable
    {
        private readonly MainForm _form;

        private readonly fileRecognitionForm _Recognform;
        private readonly string _modelPath;
        private readonly bool _isCudaNeeded;
        private WhisperProcessor _processor;
        private int elapsed_recogn_time;
        private System.Windows.Forms.Timer _recognitionTimeer;

        private string newRecognTitle;

        private TimeSpan totalDuration;

        private resultWhisperStringClass currentWhisperString;
        public List<resultWhisperStringClass> resultWhisperStringList;

        private int ETAraw = 0;
        private int ETAseconds = 0;
        private int ETAminutes = 0;

        private int elapsedMinutes = 0;
        private int elapsedSeconds = 0;

        private int percent;

        public FileRecognizer(MainForm form, fileRecognitionForm Recognform, string modelPath)
        {

            RuntimeOptions.RuntimeLibraryOrder = new List<RuntimeLibrary>
            {
                RuntimeLibrary.Cuda,
                RuntimeLibrary.Cpu,
                RuntimeLibrary.Vulkan
            };

            _Recognform = Recognform;
            _form = form;
            _modelPath = modelPath;
            // _isCudaNeeded = isCudaNeeded;
            var factory = WhisperFactory.FromPath(_modelPath);
            var builder = factory.CreateBuilder()
                               .WithLanguage("ru");
            builder.WithTemperature(0.4f);
            builder.WithBeamSearchSamplingStrategy();
            builder.WithEntropyThreshold(4.0f);
            builder.WithLogProbThreshold(0.0f);
            builder.WithProbabilities();
            builder.WithNoSpeechThreshold(0.2f);
            builder.WithThreads(8);
            _processor = builder.Build();
        }


        public async Task RecognizeFileAsyncOld(string filePath, int currentstep, ProgressBar progressBar = null)
        {
            //currentWhisperString = new resultWhisperStringClass();
            resultWhisperStringList = new List<resultWhisperStringClass>();
            if (!File.Exists(filePath))
            {
                MessageBox.Show("Файл не найден: " + filePath);
                return;
            }

            newRecognTitle = $"{_Recognform.originalText} [{currentstep}/2]"; 

            using var reader = new MediaFoundationReader(filePath);
            using var resampler = new WaveFormatConversionStream(
                new WaveFormat(16000, 1), reader);
            totalDuration = resampler.TotalTime;

            // Записываем в WAV‑поток
            using var wavStream = new MemoryStream();
            using (var writer = new WaveFileWriter(new NonClosingStreamWrapper(wavStream), new WaveFormat(16000, 1)))
            {
                _Recognform.Text = $"{newRecognTitle} сэмплирование";
                byte[] buffer = new byte[4096];
                long totalBytes = resampler.Length;
                long processedBytes = 0;
                int read;

                while ((read = resampler.Read(buffer, 0, buffer.Length)) > 0)
                {
                    writer.Write(buffer, 0, read);
                    processedBytes += read;

                    if (progressBar != null)
                    {
                        int percent = (int)(processedBytes * 100 / totalBytes);
                        progressBar.Invoke((Action)(() =>
                        {
                            progressBar.Value = Math.Min(percent, 100);
                        }));
                    }
                }

                // важно: закрыть writer, чтобы в wavStream записался корректный заголовок
                writer.Flush();
            }
            _Recognform.Text = _Recognform.originalText;
            wavStream.Position = 0;
            progressBar.Value = 0;
            _recognitionTimeer = new System.Windows.Forms.Timer();
            _recognitionTimeer.Interval = 1000;
            _recognitionTimeer.Tick += async (s, e) => await timeAppendOnTick();
            _recognitionTimeer.Start();

            percent = 1;
            elapsed_recogn_time = 0;
            await foreach (var result in _processor.ProcessAsync(wavStream))
            {
                var currentWhisperString = new resultWhisperStringClass();
                currentWhisperString.text = result.Text;
                currentWhisperString.prob = result.Probability;
                currentWhisperString.start = result.Start;
                currentWhisperString.end = result.End;

                resultWhisperStringList.Add(currentWhisperString);
                //Console.WriteLine(result.Probability);


                //_form.AppendColoredTextAlt(result.Text, onAppendTextColor);

                if (progressBar != null && totalDuration.TotalMilliseconds > 0)
                {
                    //Console.WriteLine($"распознанно: {result.End.TotalMilliseconds} из {Math.Round(totalDuration.TotalMilliseconds)}");
                    percent = (int)Math.Round(result.End.TotalMilliseconds / Math.Round(totalDuration.TotalMilliseconds) * 100.0);
                    progressBar.Invoke((Action)(() => progressBar.Value = Math.Min(100, (int)percent)));
                    //Console.WriteLine($"ETA: {ETAminutes}m {ETAseconds}s");
                    ETAraw = (int)(((float)elapsed_recogn_time / (float)percent) * (100 - percent));
                    ETAminutes = ETAraw / 60;
                    ETAseconds = ETAraw % 60;
                    //Console.WriteLine("--------------");
                    //Console.WriteLine($"({(float)elapsed_recogn_time} / {(float)percent}) * (100 - {percent})");
                    //Console.WriteLine($"{((float)elapsed_recogn_time / (float)percent) * (100 - percent)}");

                    //Console.WriteLine($"{result.Text} -> {result.Probability}");
                    //Console.WriteLine($"-----------------------------");
                }
            }
            _form.AppendTextFromFile(resultWhisperStringList);
            // Console.WriteLine($"Сейчас будет сохранён файл по пути {filePath}");
            Save(resultWhisperStringList, filePath, _modelPath);
            SaveTxt(resultWhisperStringList, filePath, _modelPath);
            progressBar.Invoke((Action)(() => progressBar.Value = 100));
            _recognitionTimeer.Stop();
            // MessageBox.Show("распознавание окончено!!!!!!!!!!!!!!!!!!!!");

            elapsed_recogn_time = 0;


        }

        public static void Save(List<resultWhisperStringClass> listToSave, string audioPath, string modelPath)
        {
            try
            {
                var modelFileName = Path.GetFileName(modelPath);
                modelFileName = modelFileName.Remove(modelFileName.LastIndexOf('.'));
                var toSaveFolder = Path.GetDirectoryName(audioPath);
                var AudioFileName = Path.GetFileName(audioPath);
                var JsonFileName = $"{AudioFileName.Remove(AudioFileName.LastIndexOf('.'))} - {modelFileName}.json";
                var jsonFilePath = Path.Combine(toSaveFolder, JsonFileName);
                var json = JsonSerializer.Serialize(listToSave, new JsonSerializerOptions { WriteIndented = true });
                File.WriteAllText(jsonFilePath, json);
                Console.WriteLine($"Сохранён файл транскрибции {jsonFilePath}");
            }
            catch (Exception ex) { Console.WriteLine($"произошла ошибка при сохранении файла транскрибциии: {ex.Message}"); }
        }

        public void SaveTxt(List<resultWhisperStringClass> listToSave, string audioPath, string modelPath)
        {

            try
            {
                var modelFileName = Path.GetFileName(modelPath);
                modelFileName = modelFileName.Remove(modelFileName.LastIndexOf('.'));
                var toSaveFolder = Path.GetDirectoryName(audioPath);
                var AudioFileName = Path.GetFileName(audioPath);
                var TxtFileName = $"{AudioFileName.Remove(AudioFileName.LastIndexOf('.'))} - {modelFileName}.txt";
                var TxtFilePath = Path.Combine(toSaveFolder, TxtFileName);
                var resultString = "";

                foreach (var str in listToSave)
                {
                    resultString += str.text;
                }

                File.WriteAllText(TxtFilePath, resultString);
                Console.WriteLine($"Сохранён файл транскрибции  в {TxtFilePath}");
            }

            catch (Exception ex) { Console.WriteLine($"произошла ошибка при сохранении файла транскрибциии: {ex.Message}"); }
        }

        private async Task timeAppendOnTick()
        {
            elapsed_recogn_time += 1;
            elapsedMinutes = elapsed_recogn_time / 60;
            elapsedSeconds = elapsed_recogn_time % 60;
            //ETAseconds -= 1;
            _Recognform.Text = $"{newRecognTitle} Осталось: {ETAminutes}м {ETAseconds}с Прошло: {elapsedMinutes}м {elapsedSeconds}с";

            await Task.Delay(50);
        }

        public void Dispose()
        {
            _processor?.DisposeAsync();
            _processor = null;
        }


        public static List<(TimeSpan Start, TimeSpan End)> MergeSegments(
            List<(TimeSpan Start, TimeSpan End)> rawSegments,
            double minDurationSec = 0.2,
            double maxSilenceGapSec = 0.8,
            double padSec = 0.1)
        {
            var merged = new List<(TimeSpan, TimeSpan)>();
            if (rawSegments.Count == 0) return merged;

            var currentStart = rawSegments[0].Start;
            var currentEnd = rawSegments[0].End;

            foreach (var seg in rawSegments.Skip(1))
            {
                if ((seg.Start - currentEnd).TotalSeconds <= maxSilenceGapSec)
                {
                    // склеиваем
                    currentEnd = seg.End;
                }
                else
                {
                    // закрываем сегмент
                    if ((currentEnd - currentStart).TotalSeconds >= minDurationSec)
                        merged.Add((currentStart - TimeSpan.FromSeconds(padSec) < TimeSpan.Zero
                                        ? TimeSpan.Zero
                                        : currentStart - TimeSpan.FromSeconds(padSec),
                                    currentEnd + TimeSpan.FromSeconds(padSec)));

                    currentStart = seg.Start;
                    currentEnd = seg.End;
                }
            }

            // последний сегмент
            if ((currentEnd - currentStart).TotalSeconds >= minDurationSec)
                merged.Add((currentStart, currentEnd + TimeSpan.FromSeconds(padSec)));

            return merged;
        }




    }

    public class SileroVadWrapper : IDisposable
    {
        private readonly InferenceSession _session;

        public SileroVadWrapper(string modelPath)
        {
            _session = new InferenceSession(modelPath);
        }

        public List<(TimeSpan Start, TimeSpan End)> GetSpeechSegments(string filePath, float threshold = 0.5f, int windowMs = 30)
        {
            var segments = new List<(TimeSpan, TimeSpan)>();

            using var reader = new MediaFoundationReader(filePath);
            using var resampler = new WaveFormatConversionStream(new WaveFormat(16000, 1), reader);

            //int windowSize = resampler.WaveFormat.SampleRate * windowMs / 1000;
            //byte[] buffer = new byte[windowSize * 2]; // 16-bit PCM
            long totalSamples = 0;

            bool inSpeech = false;
            long segStart = 0;

            // инициализируем state нулями (размер зависит от модели, у Silero VAD обычно [2,1,64])

            //var state = new DenseTensor<float>(new[] { 2, 1, 64 });
            Tensor<float> state = new DenseTensor<float>(new[] { 2, 1, 128 });

            var srTensor = new DenseTensor<long>(new long[] { 16000 }, new[] { 1 });

            int windowSize = 480; // фиксированное окно для Silero VAD
            byte[] buffer = new byte[windowSize * 2]; // 16-bit PCM
            int bytesRead;

            while ((bytesRead = resampler.Read(buffer, 0, buffer.Length)) > 0)
            {
                // если меньше 480 сэмплов — добиваем нулями
                if (bytesRead < buffer.Length)
                    Array.Clear(buffer, bytesRead, buffer.Length - bytesRead);

                var floatBuffer = new float[windowSize];
                for (int i = 0; i < windowSize; i++)
                    floatBuffer[i] = BitConverter.ToInt16(buffer, i * 2) / 32768f;

                var input = new DenseTensor<float>(floatBuffer, new[] { 1, windowSize });

                var inputs = new List<NamedOnnxValue>
                {
                    NamedOnnxValue.CreateFromTensor("input", input),
                    NamedOnnxValue.CreateFromTensor("sr", srTensor),
                    NamedOnnxValue.CreateFromTensor("state", state)
                };

                using var results = _session.Run(inputs);

                float prob = results.First(r => r.Name == "output").AsEnumerable<float>().First();
                state = results.First(r => r.Name == "stateN").AsTensor<float>();

                if (prob > threshold && !inSpeech)
                {
                    inSpeech = true;
                    segStart = totalSamples;
                }
                else if (prob <= threshold && inSpeech)
                {
                    inSpeech = false;
                    var segEnd = totalSamples;
                    segments.Add((TimeSpan.FromSeconds((double)segStart / resampler.WaveFormat.SampleRate),
                                TimeSpan.FromSeconds((double)segEnd / resampler.WaveFormat.SampleRate)));
                }

                totalSamples += floatBuffer.Length;
            }

            // если речь не закрыта в конце
            if (inSpeech)
            {
                segments.Add((TimeSpan.FromSeconds((double)segStart / resampler.WaveFormat.SampleRate),
                            TimeSpan.FromSeconds((double)totalSamples / resampler.WaveFormat.SampleRate)));
            }

            return segments;
        }


        public void Dispose() => _session.Dispose();
    }


    public class AudioBuffer : IDisposable
    {
        private readonly float[] _samples;
        private readonly WaveFormat _format;

        public AudioBuffer(string filePath)
        {
            using var reader = new MediaFoundationReader(filePath);
            using var resampler = new WaveFormatConversionStream(new WaveFormat(16000, 1), reader);
            ISampleProvider sampleProvider = resampler.ToSampleProvider();
            //using var sampleProvider = sampleProvider1;

            var buffer = new List<float>();
            float[] temp = new float[4096];
            int read;
            while ((read = sampleProvider.Read(temp, 0, temp.Length)) > 0)
            {
                for (int i = 0; i < read; i++)
                    buffer.Add(temp[i]);
            }

            _samples = buffer.ToArray();
            _format = new WaveFormat(16000, 1);
        }

        public MemoryStream GetSegment(TimeSpan start, TimeSpan end)
        {
            int startSample = (int)(start.TotalSeconds * _format.SampleRate);
            int endSample = (int)(end.TotalSeconds * _format.SampleRate);
            if (endSample > _samples.Length) endSample = _samples.Length;

            int length = endSample - startSample;
            if (length <= 0) return new MemoryStream();

            var segStream = new MemoryStream();
            using (var writer = new WaveFileWriter(new NonClosingStreamWrapper(segStream), _format))
            {
                for (int i = 0; i < length; i++)
                {
                    short sample16 = (short)(_samples[startSample + i] * short.MaxValue);
                    writer.WriteSample(sample16 / (float)short.MaxValue);
                }
                writer.Flush();
            }
            segStream.Position = 0;
            return segStream;
        }

        public void Dispose() { }
    }


}