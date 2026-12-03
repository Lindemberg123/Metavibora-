using System;
using System.IO;
using System.Linq;
using System.Reflection;
using BepInEx;
using BepInEx.Unity.IL2CPP;
using BepInEx.Logging;
using Il2CppInterop.Runtime.Injection;
using UnityEngine;

namespace Metavibora;

[BepInPlugin(Id, "Metavibora Tools", "3.3.1")]
public sealed class MetaviboraPlugin : BasePlugin
{
    public const string Id = "com.berg.metavibora";
    internal static ManualLogSource Logger;

    public override void Load()
    {
        Logger = Log;
        // BepInEx 6 owns a persistent manager GameObject. Its AddComponent<T>()
        // helper registers/attaches injected IL2CPP behaviours through the supported path.
        try
        {
            AddComponent<MetaviboraOverlay>();
            MetaviboraPlugin.Logger?.LogInfo("Metavibora: AddComponent<MetaviboraOverlay>() solicitado pelo BasePlugin.");
        }
        catch (Exception ex)
        {
            MetaviboraPlugin.Logger?.LogError("Metavibora: falha ao anexar overlay pelo BasePlugin: " + ex);
            throw;
        }

        MetaviboraPlugin.Logger?.LogInfo("Metavibora Tools 3.3.1 carregado: bloco de notas e contador de tarefas.");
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
    private bool guiReady;
    private bool overlayUpdateLogged;
    private bool onGuiLogged;
    private float nextGuiRetryTime;
    private MethodInfo guiButton;
    private MethodInfo guiLabel;
    private MethodInfo guiBox;
    private MethodInfo guiTextArea;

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
        catch { }

        MetaviboraPlugin.Logger?.LogInfo("Metavibora: overlay Start executado.");
        CacheGuiMethods();
    }

    private void CacheGuiMethods()
    {
        try
        {
            // GUI is in IMGUIModule on current Unity versions. Resolve the exact
            // assembly first instead of relying on it having been loaded already.
            var guiType = Type.GetType("UnityEngine.GUI, UnityEngine.IMGUIModule", false);

            if (guiType == null)
            {
                try
                {
                    var guiAssembly = Assembly.Load("UnityEngine.IMGUIModule");
                    guiType = guiAssembly.GetType("UnityEngine.GUI", false);
                }
                catch { }
            }

            if (guiType == null)
            {
                guiType = AppDomain.CurrentDomain.GetAssemblies()
                    .Select(a => a.GetType("UnityEngine.GUI", false))
                    .FirstOrDefault(t => t != null);
            }

            if (guiType == null)
            {
                MetaviboraPlugin.Logger?.LogWarning("Metavibora: UnityEngine.GUI não foi encontrado; nova tentativa em breve.");
                return;
            }

            guiButton = GuiReflection.FindGuiMethod(guiType, "Button");
            guiLabel = GuiReflection.FindGuiMethod(guiType, "Label");
            guiBox = GuiReflection.FindGuiMethod(guiType, "Box");
            guiTextArea = GuiReflection.FindGuiMethod(guiType, "TextArea");

            guiReady = guiButton != null && guiLabel != null &&
                       guiBox != null && guiTextArea != null;
            MetaviboraPlugin.Logger?.LogInfo($"Metavibora: IMGUI {(guiReady ? "pronto" : "incompleto")} (Button={guiButton != null}, Label={guiLabel != null}, Box={guiBox != null}, TextArea={guiTextArea != null}).");
        }
        catch (Exception ex)
        {
            guiReady = false;
            MetaviboraPlugin.Logger?.LogError("Metavibora: falha ao localizar IMGUI: " + ex);
        }
    }

    public void Update()
    {
        if (!overlayUpdateLogged)
        {
            overlayUpdateLogged = true;
            MetaviboraPlugin.Logger?.LogInfo("Metavibora: Update do overlay está ativo.");
        }
    }

    public void OnGUI()
    {
        if (!onGuiLogged)
        {
            onGuiLogged = true;
            MetaviboraPlugin.Logger?.LogInfo("Metavibora: callback OnGUI executado.");
        }

        if (!guiReady)
        {
            if (Time.unscaledTime >= nextGuiRetryTime)
            {
                nextGuiRetryTime = Time.unscaledTime + 2f;
                CacheGuiMethods();
            }
            return;
        }

        try
        {
            var width = Screen.width;
            var height = Screen.height;

            var taskText = GetTaskCounterText();
            if (!string.IsNullOrEmpty(taskText))
                guiLabel.Invoke(null, new object[] { new Rect(16, 16, 230, 32), taskText });

            if ((bool)guiButton.Invoke(null, new object[] {
                    new Rect(Math.Max(8, width - 154), 16, 138, 36), "Bloco de notas" }))
                notesOpen = !notesOpen;

            if (!notesOpen) return;

            var panelWidth = Math.Min(500, Math.Max(280, width - 32));
            var panelHeight = Math.Min(390, Math.Max(240, height - 80));
            var x = (width - panelWidth) / 2f;
            var y = (height - panelHeight) / 2f;
            var panel = new Rect(x, y, panelWidth, panelHeight);

            guiBox.Invoke(null, new object[] { panel, "METAVIBORA | BLOCO DE NOTAS" });

            var edited = guiTextArea.Invoke(null, new object[] {
                new Rect(x + 14, y + 42, panelWidth - 28, panelHeight - 100), notes
            }) as string;
            if (edited != null) notes = edited;

            if ((bool)guiButton.Invoke(null, new object[] {
                    new Rect(x + 14, y + panelHeight - 48, 112, 32), "Salvar" }))
                SaveNotes();

            if ((bool)guiButton.Invoke(null, new object[] {
                    new Rect(x + panelWidth - 126, y + panelHeight - 48, 112, 32), "Fechar" }))
            {
                SaveNotes();
                notesOpen = false;
            }
        }
        catch (Exception ex)
        {
            // Do not break the game HUD if an optional UI method is unavailable.
            guiReady = false;
            MetaviboraPlugin.Logger?.LogError("Metavibora: erro ao desenhar interface: " + ex);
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
        catch { }
    }

    private string GetTaskCounterText()
    {
        try
        {
            var player = GetStaticMemberValue(typeof(PlayerControl), "LocalPlayer");
            if (player == null) return "";

            var tasks = GetMemberValue(player, "myTasks") ??
                        GetMemberValue(player, "Tasks");
            if (tasks == null) return "";

            var countValue = GetMemberValue(tasks, "Count") ??
                             GetMemberValue(tasks, "Length");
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

                    var isComplete = GetMemberValue(task, "IsComplete") ??
                                     GetMemberValue(task, "isComplete") ??
                                     GetMemberValue(task, "Complete");
                    if (isComplete != null && Convert.ToBoolean(isComplete))
                        completed++;
                }
            }

            return $"Tarefas: {completed}/{total}";
        }
        catch
        {
            return "";
        }
    }

    private static object GetStaticMemberValue(Type type, string name)
    {
        if (type == null) return null;
        var property = type.GetProperty(name, StaticFlags);
        if (property != null) return property.GetValue(null);
        var field = type.GetField(name, StaticFlags);
        return field?.GetValue(null);
    }

    private static object GetMemberValue(object instance, string name)
    {
        if (instance == null) return null;

        var type = instance.GetType();
        var property = type.GetProperty(name, InstanceFlags);
        if (property != null) return property.GetValue(instance);

        var field = type.GetField(name, InstanceFlags);
        return field?.GetValue(instance);
    }

    public void OnDestroy()
    {
        SaveNotes();
    }
}

// Kept outside the Il2Cpp MonoBehaviour: reflection metadata return types must
// not be exposed as methods on an injected IL2CPP component.
internal static class GuiReflection
{
    internal static MethodInfo FindGuiMethod(Type guiType, string name)
    {
        if (guiType == null) return null;

        return guiType.GetMethods(BindingFlags.Public | BindingFlags.Static)
            .FirstOrDefault(method =>
            {
                if (method.Name != name) return false;
                var parameters = method.GetParameters();
                return parameters.Length == 2 &&
                       parameters[0].ParameterType == typeof(Rect) &&
                       parameters[1].ParameterType == typeof(string);
            });
    }
}
