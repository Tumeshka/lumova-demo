using System;
using System.Collections;
using UnityEngine;
using UnityEngine.Networking;

public class TextToSpeechService : MonoBehaviour
{
    public float speechRate = 1.0f;
    
    public void SpeakText(string text, Action onComplete = null)
    {
        StartCoroutine(Speak(text, onComplete));
    }

    private IEnumerator Speak(string text, Action onComplete)
    {
        Debug.Log($"[TTS] Speaking: {text}");
        
        yield return StartCoroutine(EdgeTTS(text));
        
        Debug.Log($"[TTS] Finished speaking");
        onComplete?.Invoke();
    }
    
    private IEnumerator EdgeTTS(string text)
    {
        string tempFile = $"/tmp/tts_audio_{UnityEngine.Random.Range(1000, 9999)}.mp3";
        string cleanText = SanitizeText(text);
        
        var process = new System.Diagnostics.Process();
        process.StartInfo.FileName = "/home/tumendambiev/.local/bin/edge-tts";
        process.StartInfo.Arguments = $"--voice en-US-AriaNeural --rate {GetRateString()} --text \"{cleanText}\" --write-media \"{tempFile}\"";
        process.StartInfo.UseShellExecute = false;
        process.StartInfo.CreateNoWindow = true;
        process.StartInfo.RedirectStandardOutput = true;
        process.StartInfo.RedirectStandardError = true;
        
        Debug.Log($"[TTS] Command: {process.StartInfo.FileName} {process.StartInfo.Arguments}");
        
        bool processSucceeded = false;
        
        try
        {
            process.Start();
            process.WaitForExit(10000); // 10 second timeout
            
            if (process.ExitCode == 0)
            {
                processSucceeded = true;
            }
            else
            {
                string error = process.StandardError.ReadToEnd();
                Debug.LogError($"[TTS] Edge TTS failed: {error}");
            }
        }
        catch (Exception e)
        {
            Debug.LogError($"[TTS] Edge TTS error: {e.Message}");
        }
        finally
        {
            process.Dispose();
        }
        
        // Play audio if process succeeded (outside try-catch)
        if (processSucceeded)
        {
            yield return new WaitForSeconds(0.5f);
            yield return StartCoroutine(PlayAudioFile(tempFile));
        }
    }

    private IEnumerator PlayAudioFile(string tempFile)
    {
        if (System.IO.File.Exists(tempFile))
        {
            using (UnityWebRequest request = UnityWebRequestMultimedia.GetAudioClip($"file://{tempFile}", AudioType.MPEG))
            {
                yield return request.SendWebRequest();
                
                if (request.result == UnityWebRequest.Result.Success)
                {
                    AudioClip clip = DownloadHandlerAudioClip.GetContent(request);
                    if (clip != null)
                    {
                        AudioSource audioSource = GetComponent<AudioSource>() ?? gameObject.AddComponent<AudioSource>();
                        audioSource.clip = clip;
                        audioSource.Play();
                        
                        while (audioSource.isPlaying)
                        {
                            yield return new WaitForSeconds(0.1f);
                        }
                    }
                }
            }
            
            // Clean up
            try { System.IO.File.Delete(tempFile); } catch { }
        }
    }

    private string GetRateString()
    {
        float rate = (speechRate - 1.0f) * 50f;
        rate = Mathf.Clamp(rate, -50f, 50f);
        return rate >= 0 ? $"+{rate:F0}%" : $"{rate:F0}%";
    }

    private string SanitizeText(string text)
    {
        if (string.IsNullOrEmpty(text)) return "Hello";
        
        string cleaned = text
            .Replace("\"", "'")
            .Replace("\n", " ")
            .Replace("\r", " ")
            .Replace("\t", " ")
            .Trim();
        
        if (string.IsNullOrEmpty(cleaned)) cleaned = "Hello";
        if (cleaned.Length > 200) cleaned = cleaned.Substring(0, 200);
        
        return cleaned;
    }

    public void StopSpeaking()
    {
        StopAllCoroutines();
        AudioSource audioSource = GetComponent<AudioSource>();
        if (audioSource != null && audioSource.isPlaying)
        {
            audioSource.Stop();
        }
    }
    
    [ContextMenu("Test TTS")]
    public void TestTTS()
    {
        SpeakText("Hello! This is a test of the text to speech system.");
    }
}