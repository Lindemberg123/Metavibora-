using System;
using System.IO;
using System.Reflection;
using BepInEx;
using BepInEx.Unity.IL2CPP;
using BepInEx.Logging;
using Il2CppInterop.Runtime.Injection;
using UnityEngine;

namespace Metavibora;

[BepInPlugin(Id, "Metavibora Tools", "3.3.0")]
public sealed class MetaviboraPlugin : BasePlugin
{
    public const string Id = "com.berg.metavibora";
    internal static ManualLogSource Logger;

    public override void Load()
    {
        Logger = Log;
        ClassInjector.RegisterTypeInIl2Cpp<MetaviboraOverlay>();

        var gameObject = new GameObject("MetaviboraTools");
        UnityEngine.Object.DontDestroyOnLoad(gameObject);
        gameObject.AddComponent<MetaviboraOverlay>();

        Logger.LogInfo("Metavibora Tools 3.3.0 carregado: bloco de notas e contador de tarefas.");
    }
}

public sealed class MetaviboraOverlay : MonoBehaviour
{
    private static readonly BindingFlags InstanceFlags =
        BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
    private static readonly BindingFlags StaticFlags =
        BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;

    private string notes = "";
    private string notesPath = "";
    private bool notesOpen;
    private bool startLogged;
    private bool onGuiLogged;
    private float nextSaveTime;

    public MetaviboraOverlay(IntPtr ptr) : base(ptr) { }

    public void Start()
    {
        try
        {
            Directory.CreateDirectory(Paths.ConfigPath);
            notesPath = Path.Combine(Paths.ConfigPath, "metavibora-notes.txt");
            if (File.Exists(notesPath))
                notes = File.ReadAllText(notesPath);
        }
        catch (Exception ex)
        {
            MetaviboraPlugin.Logger?.LogError("Metavibora: não foi possível carregar as anotações: " + ex);
        }

        MetaviboraPlugin.Logger?.LogInfo("Metavibora: overlay inicializado.");
    }

    public void Update()
    {
        // Salvamento periódico para evitar perder texto ao fechar o jogo.
        if (notesOpen && Time.unscaledTime >= nextSaveTime)
        {
            nextSaveTime = Time.unscaledTime + 10f;
            SaveNotes();
        }
    }

    public void OnGUI()
    {
        if (!onGuiLogged)
        {
            onGuiLogged = true;
            MetaviboraPlugin.Logger?.LogInfo("Metavibora: OnGUI recebido pelo Unity.");
        }

        try
        {
            GUI.depth = -1000;
            var width = Screen.width;
            var taskText = GetTaskCounterText();

            if (!string.IsNullOrEmpty(taskText))
                GUI.Label(new Rect(16, 16, 240, 34), taskText);

            if (GUI.Button(new Rect(Math.Max(8, width - 164), 16, 148, 38), "Bloco de notas"))
                notesOpen = !notesOpen;

            if (!notesOpen)
                return;

            var panelWidth = Math.Min(520, Math.Max(280, width - 32));
            var panelHeight = Math.Min(410, Math.Max(230, Screen.height - 48));
            var x = (width - panelWidth) / 2f;
            var y = (Screen.height - panelHeight) / 2f;

            GUI.Box(new Rect(x, y, panelWidth, panelHeight), "METAVIBORA  |  BLOCO DE NOTAS");
            notes = GUI.TextArea(
                new Rect(x + 14, y + 42, panelWidth - 28, panelHeight - 104),
                notes ?? "");

            if (GUI.Button(new Rect(x + 14, y + panelHeight - 48, 112, 32), "Salvar"))
                SaveNotes();

            if (GUI.Button(new Rect(x + panelWidth - 126, y + panelHeight - 48, 112, 32), "Fechar"))
            {
                SaveNotes();
                notesOpen = false;
            }
        }
        catch (Exception ex)
        {
            MetaviboraPlugin.Logger?.LogError("Metavibora: erro no OnGUI: " + ex);
        }
    }

    private void SaveNotes()
    {
        try
        {
            if (string.IsNullOrEmpty(notesPath))
            {
                Directory.CreateDirectory(Paths.ConfigPath);
                notesPath = Path.Combine(Paths.ConfigPath, "metavibora-notes.txt");
            }
            File.WriteAllText(notesPath, notes ?? "");
        }
        catch (Exception ex)
        {
            MetaviboraPlugin.Logger?.LogError("Metavibora: falha ao salvar anotações: " + ex);
        }
    }

    private string GetTaskCounterText()
    {
        try
        {
            var player = GetStaticMemberValue(typeof(PlayerControl), "LocalPlayer");
            if (player == null) return "";

            var tasks = GetMemberValue(player, "myTasks") ?? GetMemberValue(player, "Tasks");
            if (tasks == null) return "";

            var countValue = GetMemberValue(tasks, "Count") ?? GetMemberValue(tasks, "Length");
            if (countValue == null) return "";

            var total = Convert.ToInt32(countValue);
            var completed = 0;
            var itemProperty = tasks.GetType().GetProperty("Item", InstanceFlags);

            if (itemProperty != null)
            {
                for (var i = 0; i < total; i++)
                {
                    var task = itemProperty.GetValue(tasks, new object[] { i });
                    if (task == null) continue;

                    var complete = GetMemberValue(task, "IsComplete") ??
                                   GetMemberValue(task, "isComplete") ??
                                   GetMemberValue(task, "Complete");
                    if (complete != null && Convert.ToBoolean(complete))
                        completed++;
                }
            }

            return $"Tarefas: {completed}/{total}";
        }
        catch (Exception ex)
        {
            MetaviboraPlugin.Logger?.LogDebug("Metavibora: contador ainda indisponível: " + ex.Message);
            return "";
        }
    }

    private static object GetStaticMemberValue(Type type, string name)
    {
        if (type == null) return null;
        var property = type.GetProperty(name, StaticFlags);
        if (property != null) return property.GetValue(null);
        return type.GetField(name, StaticFlags)?.GetValue(null);
    }

    private static object GetMemberValue(object instance, string name)
    {
        if (instance == null) return null;
        var type = instance.GetType();
        var property = type.GetProperty(name, InstanceFlags);
        if (property != null) return property.GetValue(instance);
        return type.GetField(name, InstanceFlags)?.GetValue(instance);
    }

    public void OnDestroy()
    {
        SaveNotes();
    }
}
