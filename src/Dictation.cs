using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using System.Windows.Forms;
using Microsoft.Web.WebView2.Core;

namespace Ailo
{
    internal sealed partial class Browser
    {
        private readonly object speechLock = new object();
        private IntPtr speechModel;
        private string speechLanguage;
        private int voiceRequest;
        private bool recognizing;

        [DllImport("libvosk.dll", CallingConvention = CallingConvention.Cdecl)]
        private static extern IntPtr vosk_model_new([MarshalAs(UnmanagedType.LPUTF8Str)] string path);
        [DllImport("libvosk.dll", CallingConvention = CallingConvention.Cdecl)]
        private static extern void vosk_model_free(IntPtr model);
        [DllImport("libvosk.dll", CallingConvention = CallingConvention.Cdecl)]
        private static extern IntPtr vosk_recognizer_new(IntPtr model,float sampleRate);
        [DllImport("libvosk.dll", CallingConvention = CallingConvention.Cdecl)]
        private static extern int vosk_recognizer_accept_waveform(IntPtr recognizer, byte[] audio,int length);
        [DllImport("libvosk.dll", CallingConvention = CallingConvention.Cdecl)]
        private static extern IntPtr vosk_recognizer_result(IntPtr recognizer);
        [DllImport("libvosk.dll", CallingConvention = CallingConvention.Cdecl)]
        private static extern IntPtr vosk_recognizer_final_result(IntPtr recognizer);
        [DllImport("libvosk.dll", CallingConvention = CallingConvention.Cdecl)]
        private static extern void vosk_recognizer_free(IntPtr recognizer);
        [DllImport("libvosk.dll", CallingConvention = CallingConvention.Cdecl)]
        private static extern void vosk_set_log_level(int level);

        private bool VoiceAllowed
        {
            get {
                return current != null && preferences != null &&
                    !preferences.blockMicrophone && preferences.voiceConsent == "allow";
            }
        }

        private void BeginDictation(Command cmd)
        {
            if (!VoiceAllowed || cmd.id < 1 || !ContainsFocus) return;
            if (recognizing)
            {
                shell.CoreWebView2.PostWebMessageAsJson(json.Serialize(new { voiceResult = cmd.id, text = "", error = "Предыдущая запись ещё распознаётся." }));
                return;
            }
            voiceRequest = cmd.id;
            shell.CoreWebView2.PostWebMessageAsJson(json.Serialize(new { voiceReady = voiceRequest }));
        }

        private void CheckShellPermission(object sender, CoreWebView2PermissionRequestedEventArgs e)
        {
            e.SavesInProfile = false;
            Uri origin;
            bool capture = e.PermissionKind == CoreWebView2PermissionKind.Microphone &&
                VoiceAllowed && voiceRequest != 0 && Uri.TryCreate(e.Uri,UriKind.Absolute,out origin) &&
                origin.GetLeftPart(UriPartial.Authority) == "https://ailo.invalid";
            e.State = capture ? CoreWebView2PermissionState.Allow : CoreWebView2PermissionState.Deny;
        }

        private static string SpeechText(IntPtr response, JavaScriptSerializer serializer)
        {
            if (response == IntPtr.Zero) return "";
            int length = 0;
            while (length < 65536 && Marshal.ReadByte(response,length) != 0) length++;
            var bytes = new byte[length];
            Marshal.Copy(response,bytes,0,length);
            var data = serializer.Deserialize<Dictionary<string,object>>(Encoding.UTF8.GetString(bytes));
            object text;
            return data.TryGetValue("text",out text) ? (text as string ?? "").Trim() : "";
        }

        private string DecodeSpeech(byte[] pcm,string language)
        {
            lock (speechLock)
            {
                if (speechModel == IntPtr.Zero || speechLanguage != language)
                {
                    if (speechModel != IntPtr.Zero) vosk_model_free(speechModel);
                    speechModel = IntPtr.Zero;
                    vosk_set_log_level(-1);
                    speechModel = vosk_model_new(Path.Combine(Application.StartupPath,"voice-"+language));
                    if (speechModel == IntPtr.Zero) throw new InvalidOperationException("Vosk model unavailable");
                    speechLanguage = language;
                }
                var recognizer = vosk_recognizer_new(speechModel,16000);
                if (recognizer == IntPtr.Zero) throw new InvalidOperationException("Vosk recognizer unavailable");
                try
                {
                    var serializer = new JavaScriptSerializer();
                    var parts = new List<string>();
                    var chunk = new byte[8000];
                    for (int offset=0; offset<pcm.Length; offset+=chunk.Length)
                    {
                        int size = Math.Min(pcm.Length-offset,chunk.Length);
                        Buffer.BlockCopy(pcm,offset,chunk,0,size);
                        if (vosk_recognizer_accept_waveform(recognizer,chunk,size) > 0)
                            parts.Add(SpeechText(vosk_recognizer_result(recognizer),serializer));
                    }
                    parts.Add(SpeechText(vosk_recognizer_final_result(recognizer),serializer));
                    return String.Join(" ",parts.FindAll(s=>s.Length>0));
                }
                finally { vosk_recognizer_free(recognizer); }
            }
        }

        private void CloseSpeech()
        {
            if (!System.Threading.Monitor.TryEnter(speechLock)) return;
            try
            {
                if (speechModel != IntPtr.Zero) vosk_model_free(speechModel);
                speechModel = IntPtr.Zero;
            }
            finally { System.Threading.Monitor.Exit(speechLock); }
        }

        private async void Transcribe(Command cmd)
        {
            if (!VoiceAllowed || voiceRequest == 0 || voiceRequest != cmd.id || recognizing) return;
            voiceRequest = 0;
            recognizing = true;
            string result = "", error = "";
            try
            {
                if (String.IsNullOrEmpty(cmd.url) || cmd.url.Length > 1100000) throw new FormatException();
                var pcm = Convert.FromBase64String(cmd.url);
                if (pcm.Length < 3200 || pcm.Length % 2 != 0) throw new FormatException();
                string language = cmd.provider == "en" ? "en" : "ru";
                result = await Task.Run(()=>DecodeSpeech(pcm,language));
                if (result.Length == 0) error = "Речь не разобрана. Попробуйте ещё раз.";
            }
            catch (FormatException) { error = "Запись слишком короткая или недоступна."; }
            catch (Exception ex)
            {
#if SMOKE
                Console.Error.WriteLine(ex);
#else
                System.Diagnostics.Trace.WriteLine(ex.Message);
#endif
                error = "Не удалось запустить локальное распознавание речи.";
            }
            finally { recognizing = false; }
            if (!IsDisposed && !Disposing && VoiceAllowed)
                shell.CoreWebView2.PostWebMessageAsJson(json.Serialize(new { voiceResult = cmd.id, text = result, error }));
        }
    }
}
