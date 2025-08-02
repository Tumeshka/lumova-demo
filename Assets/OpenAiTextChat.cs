using OpenAI_API;
using OpenAI_API.Chat;
using OpenAI_API.Models;
using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

[RequireComponent(typeof(AudioSource))]
public class OpenAiTextChat : MonoBehaviour
{
    /* ------------ Inspector fields ------------ */
    public GameObject conversationCamera;
    public AudioClip startSound;
    public AudioClip stopSound;
    public AudioClip sendSound;
    public AudioClip receiveSound;

    [Header("Dialogue")]
    public string botName = "Bot";
    [TextArea(5, 20)]
    public string initialRole = "You are a kind villager in the town of Vibeland";
    public string startString = "Approaching the villager..";

    [Header("Voice-over (Edge TTS)")]
    public bool enableVoiceOver = true;

    /* ------------ private state ------------ */
    private GameObject chatUI;
    private AudioSource audioSource;
    private TMP_InputField inputField;
    private Button okButton;
    private TMP_Text outputField;
    private GameObject player;

    private OpenAIAPI api;
    private List<ChatMessage> messages;
    private TextToSpeechService ttsService;

    public static string latestResponseMessage = "";

    /* ========== Unity lifecycle ========== */

    private void OnEnable()
    {
        /* -- sound */
        audioSource = GetComponent<AudioSource>();
        audioSource.clip = startSound;
        audioSource.Play();

        /* -- player & camera */
        player = GameObject.FindGameObjectWithTag("Player");
        player.GetComponent<PlayerFunctions>()?.DisablePlayer();
        conversationCamera.SetActive(true);

        /* -- chat UI */
        chatUI = GameObject.FindGameObjectWithTag("ChatUI");
        chatUI.GetComponent<Canvas>().enabled = true;
        inputField = chatUI.GetComponentInChildren<TMP_InputField>();
        okButton   = chatUI.GetComponentInChildren<Button>();
        outputField = chatUI.GetComponentInChildren<TMP_Text>();

        /* -- OpenAI */
        api = new OpenAIAPI(ReadOpenAIKeyFromFile());
        // Create a NEW messages list for THIS specific NPC conversation
        messages = new List<ChatMessage> { new ChatMessage(ChatMessageRole.System, initialRole) };
        
        // Clear any existing listeners and add fresh one
        okButton.onClick.RemoveAllListeners();
        okButton.onClick.AddListener(GetResponse);

        /* -- TTS */
        ttsService = GetComponent<TextToSpeechService>() ?? 
                     gameObject.AddComponent<TextToSpeechService>();

        /* -- UI init */
        inputField.text = "";
        outputField.text = startString;
        
        Debug.Log($"[OpenAiTextChat] {gameObject.name} initialized with role: {initialRole.Substring(0, Math.Min(50, initialRole.Length))}...");
    }

    private void OnDisable()
    {
        // Clean up when conversation ends
        if (okButton != null)
        {
            okButton.onClick.RemoveAllListeners();
        }
        
        // Clear this NPC's conversation history
        messages?.Clear();
        messages = null;
    }

    private void Update()
    {
        if (Input.GetKeyUp(KeyCode.Escape)) StopConversation();
        if (Input.GetKeyUp(KeyCode.Return)) okButton.onClick.Invoke();
    }

    /* ========== Conversation control ========== */

    private void StopConversation()
    {
        ttsService?.StopSpeaking();

        audioSource.PlayOneShot(stopSound);
        chatUI.GetComponent<Canvas>().enabled = false;
        conversationCamera.SetActive(false);

        player.GetComponent<PlayerFunctions>()?.EnablePlayer();

        GetComponent<BotIdle>().enabled = true;
        enabled = false;
    }

    private async void GetResponse()
    {
        if (inputField.text.Length == 0) return;

        audioSource.PlayOneShot(sendSound);
        okButton.interactable = false;

        var userMessage = new ChatMessage(ChatMessageRole.User,
            inputField.text.Length > 100 ? inputField.text.Substring(0, 100) : inputField.text);

        messages.Add(userMessage);
        outputField.text = $"You: {userMessage.Content}";
        inputField.text = "";

        try
        {
            var chatResult = await api.Chat.CreateChatCompletionAsync(new ChatRequest
            {
                Model       = Model.ChatGPTTurbo,
                Temperature = 0.1,
                MaxTokens   = 90,
                Messages    = messages
            });

            var responseMessage = chatResult.Choices[0].Message;
            latestResponseMessage = responseMessage.Content;
            messages.Add(responseMessage);

            outputField.text = $"You: {userMessage.Content}\n\n{botName}: {responseMessage.Content}";
            audioSource.PlayOneShot(receiveSound);

            if (enableVoiceOver && ttsService != null)
            {
                ttsService.SpeakText(responseMessage.Content,
                    () => okButton.interactable = true);   // re-enable when done
            }
            else
            {
                okButton.interactable = true;
            }
        }
        catch (Exception e)
        {
            outputField.text = $"Sorry, something went wrong: {e.Message}";
            okButton.interactable = true;
        }
    }

    /* ========== Helpers ========== */

    // --------------- keep this ---------------
    private string ReadOpenAIKeyFromFile()
    {
        const string filePath = "/home/tumendambiev/Unity/Unity-ChatGPT-NPCs/.openai";
        if (!System.IO.File.Exists(filePath)) return null;

        foreach (var line in System.IO.File.ReadAllLines(filePath))
            if (line.StartsWith("OPENAI_KEY="))
                return line.Substring("OPENAI_KEY=".Length);

        return null;
    }
}