using System;
using System.Collections;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using Unity.Collections;
using UnityEditor;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.SceneManagement;
using UnityEngine.UIElements;
using Object = UnityEngine.Object;

public static partial class GameplayVideo
{
    private const string CaptureObjectName = "Gameplay video capture";

    public static object Start(string output, int seconds, int framesPerSecond)
    {
        if (!Application.isPlaying)
            throw new InvalidOperationException("Start Play Mode before recording.");
        if (GameObject.Find(CaptureObjectName) != null)
            throw new InvalidOperationException("A take is already recording.");
        if (seconds <= 0 || framesPerSecond < 15 || framesPerSecond > 60)
            throw new ArgumentOutOfRangeException(nameof(seconds), "Use a positive duration and 15–60 fps.");

        var folder = Path.GetFullPath(output);
        if (Directory.Exists(folder) && Directory.EnumerateFileSystemEntries(folder).Any())
            throw new IOException("Choose a new folder for the take.");

        var view = EditorWindow.GetWindow(typeof(EditorWindow).Assembly.GetType("UnityEditor.GameView"));
        view.Focus();
        Directory.CreateDirectory(folder);
        var host = new GameObject(CaptureObjectName);
        host.hideFlags = HideFlags.HideAndDontSave;
        host.AddComponent<CaptureHost>().StartCoroutine(Capture(host, folder, seconds, framesPerSecond));
        return new { folder, seconds, framesPerSecond };
    }

    private static IEnumerator Capture(GameObject host, string folder, int seconds, int fps)
    {
        var config = AudioSettings.GetConfiguration();
        if (config.speakerMode != AudioSpeakerMode.Stereo)
        {
            Object.Destroy(host);
            throw new InvalidOperationException("Set Unity output to stereo before recording.");
        }

        string audioFile = Path.Combine(folder, "audio.wav");
        using var audio = new BinaryWriter(File.Create(audioFile));
        var endOfFrame = new WaitForEndOfFrame();
        int oldWidth = Screen.width;
        int oldHeight = Screen.height;
        float oldCaptureDelta = Time.captureDeltaTime;
        int samples = 0;
        int frames = 0;
        bool audioStarted = false;
        int width = 0;
        int height = 0;
        try
        {
            WriteWaveHeader(audio, config.sampleRate);
            Time.captureDeltaTime = 1f / fps;
            yield return null;
            audioStarted = AudioRenderer.Start();
            if (!audioStarted)
                throw new InvalidOperationException("Unity AudioRenderer could not start.");
            for (int frame = 0; frame < fps * seconds; frame++)
            {
                DirectFrame(frame, fps);
                yield return endOfFrame;
                Texture2D image = ScreenCapture.CaptureScreenshotAsTexture();
                try
                {
                    if (frame == 0)
                    {
                        width = image.width;
                        height = image.height;
                    }
                    if (image.width != width || image.height != height)
                        throw new InvalidOperationException("Game View size changed during recording.");
                    File.WriteAllBytes(Path.Combine(folder, $"frame-{frame:D5}.jpg"), image.EncodeToJPG(94));
                }
                finally
                {
                    Object.Destroy(image);
                }

                using (var buffer = new NativeArray<float>(2 * AudioRenderer.GetSampleCountForCaptureFrame(),
                    Allocator.Temp, NativeArrayOptions.UninitializedMemory))
                {
                    if (!AudioRenderer.Render(buffer))
                        throw new InvalidOperationException("Unity AudioRenderer could not render a frame.");
                    foreach (float sample in buffer)
                        audio.Write(sample);
                    samples += buffer.Length;
                }
                frames++;
                yield return null;
            }
        }
        finally
        {
            if (audioStarted)
                AudioRenderer.Stop();
            Time.captureDeltaTime = oldCaptureDelta;
            FinishTake(folder);
            int bytes = samples * sizeof(float);
            audio.BaseStream.Position = 4;
            audio.Write(36 + bytes);
            audio.BaseStream.Position = 40;
            audio.Write(bytes);
            File.WriteAllText(Path.Combine(folder, "capture.txt"),
                $"Frames: {frames}/{fps * seconds}\nFPS: {fps}\nSize: {width} x {height}\n" +
                $"Audio: {(double)samples / (2 * config.sampleRate):0.000} s\n" +
                $"Game View at start: {oldWidth} x {oldHeight}");
            Object.Destroy(host);
        }
    }

    static partial void DirectFrame(int frame, int fps);
    static partial void FinishTake(string folder);

    private static void WriteWaveHeader(BinaryWriter audio, int sampleRate)
    {
        void Tag(string value) => audio.Write(Encoding.ASCII.GetBytes(value));
        Tag("RIFF");
        audio.Write(0);
        Tag("WAVE");
        Tag("fmt ");
        audio.Write(16);
        audio.Write((short)3);
        audio.Write((short)2);
        audio.Write(sampleRate);
        audio.Write(sampleRate * 8);
        audio.Write((short)8);
        audio.Write((short)32);
        Tag("data");
        audio.Write(0);
    }

    private sealed class CaptureHost : MonoBehaviour { }
}
