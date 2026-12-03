using System;
using System.IO;
using System.Linq;
using System.Reflection;
using BepInEx;
using BepInEx.Unity.IL2CPP;
using Il2CppInterop.Runtime.Injection;
using UnityEngine;

namespace Metavibora;

[BepInPlugin(Id, "Metavibora Tools", "3.0.0")]
public sealed class MetaviboraPlugin : BasePlugin
{
    public const string Id = "com.berg.metavibora";

    public override void Load()
    {
        ClassInjector.RegisterTypeInIl2Cpp<MetaviboraOverlay>();

        var gameObject = new GameObject("MetaviboraTools");
        UnityEngine.Object.DontDestroyOnLoad(gameObject);
        gameObject.AddComponent<MetaviboraOverlay>();

        Log.LogInfo("Metavibora Tools carregado: bloco de notas e contador de tarefas.");
    }
}

public sealed class MetaviboraOverlay : MonoBehaviour
{
    private const int WindowId = 51503;
    private static readonly BindingFlags InstanceFlags =
        BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
    private static readonly BindingFlags StaticFlags =
        BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;

    private string notes = "";
    private string notesPath = "";
    private bool notesOpen;
    private Rect notesWindow = new Rect(0, 0, 440, 330);

    private Type guiType;
    private MethodInfo guiButton;
    private MethodInfo guiLabel;
    private MethodInfo guiTextArea;
    private MethodInfo guiWindow;
    private MethodInfo guiDragWindow;
    private Delegate windowCallback;

    public MetaviboraOverlay(IntPtr ptr) : base(ptr) { }

    private void Start()
    {
        try
        {
            Directory.CreateDirectory(Paths.ConfigPath);
            notesPath = Path.Combine(Paths.ConfigPath, "metavibora-notes.txt");
            if (File.Exists(notesPath))
                notes = File.ReadAllText(notesPath);
        }
        catch { }

        CacheGuiMethods();
        if (guiType != null && guiWindow != null)
        {
            var callbackType = guiWindow.GetParameters()[2].ParameterType;
            var callbackMethod = GetType().GetMethod(
                nameof(DrawNotesWindow), InstanceFlags);
            windowCallback = Delegate.CreateDelegate(callbackType, this, callbackMethod);
        }
    }

    private void CacheGuiMethods()
    {
        guiType = AppDomain.CurrentDomain.GetAssemblies()
            .Select(a => a.GetType("UnityEngine.GUI", false))
            .FirstOrDefault(t => t != null);

        if (guiType == null) return;

        guiButton = GuiReflection.FindGuiMethod(guiType, "Button", 2);
        guiLabel = GuiReflection.FindGuiMethod(guiType, "Label", 2);
        guiTextArea = GuiReflection.FindGuiMethod(guiType, "TextArea", 2);
        guiWindow = guiType.GetMethods(BindingFlags.Public | BindingFlags.Static)
            .FirstOrDefault(m =>
            {
                if (m.Name != "Window") return false;
                var p = m.GetParameters();
                return p.Length == 4 &&
                       p[0].ParameterType == typeof(int) &&
                       p[1].ParameterType == typeof(Rect) &&
                       typeof(Delegate).IsAssignableFrom(p[2].ParameterType) &&
                       p[3].ParameterType == typeof(string);
            });
        guiDragWindow = guiType.GetMethods(BindingFlags.Public | BindingFlags.Static)
            .FirstOrDefault(m => m.Name == "DragWindow" &&
                                 m.GetParameters().Length == 1 &&
                                 m.GetParameters()[0].ParameterType == typeof(Rect));
    }


    private void OnGUI()
    {
        if (guiType == null || guiButton == null || guiLabel == null) return;

        try
        {
            var width = Screen.width;
            var taskText = GetTaskCounterText();

            if (!string.IsNullOrEmpty(taskText))
                guiLabel.Invoke(null, new object[] { new Rect(18, 18, 220, 28), taskText });

            if ((bool)guiButton.Invoke(null, new object[] {
                    new Rect(width - 142, 18, 124, 32), "Bloco de notas" }))
                notesOpen = !notesOpen;

            if (notesOpen && guiWindow != null && windowCallback != null)
            {
                notesWindow.x = Math.Max(8, (width - notesWindow.width) / 2);
                notesWindow.y = Math.Max(45, (Screen.height - notesWindow.height) / 2);
                notesWindow = (Rect)guiWindow.Invoke(null, new object[] {
                    WindowId, notesWindow, windowCallback, "Metavibora | Anotações"
                });
            }
        }
        catch { }
    }

    private void DrawNotesWindow(int id)
    {
        if (guiTextArea != null)
        {
            var edited = guiTextArea.Invoke(null, new object[] {
                new Rect(14, 34, notesWindow.width - 28, notesWindow.height - 82), notes
            }) as string;

            if (edited != null) notes = edited;
        }

        if (guiButton != null)
        {
            if ((bool)guiButton.Invoke(null, new object[] {
                    new Rect(14, notesWindow.height - 40, 110, 28), "Salvar" }))
                SaveNotes();

            if ((bool)guiButton.Invoke(null, new object[] {
                    new Rect(notesWindow.width - 124, notesWindow.height - 40, 110, 28), "Fechar" }))
            {
                SaveNotes();
                notesOpen = false;
            }
        }

        guiDragWindow?.Invoke(null, new object[] { new Rect(0, 0, notesWindow.width, 28) });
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
            var playerProperty = typeof(PlayerControl).GetProperty("LocalPlayer", StaticFlags);
            var player = playerProperty?.GetValue(null);
            if (player == null) return "";

            var tasks = GetMemberValue(player, "myTasks") ??
                        GetMemberValue(player, "Tasks");
            if (tasks == null) return "";

            var countValue = GetMemberValue(tasks, "Count");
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

    private static object GetMemberValue(object instance, string name)
    {
        if (instance == null) return null;

        var type = instance.GetType();
        var property = type.GetProperty(name, InstanceFlags);
        if (property != null) return property.GetValue(instance);

        var field = type.GetField(name, InstanceFlags);
        return field?.GetValue(instance);
    }

    private void OnDestroy()
    {
        SaveNotes();
    }
}

internal static class GuiReflection
{
    internal static MethodInfo FindGuiMethod(Type guiType, string name, int parameterCount)
    {
        if (guiType == null) return null;
        return guiType.GetMethods(BindingFlags.Public | BindingFlags.Static)
            .FirstOrDefault(m =>
            {
                var parameters = m.GetParameters();
                return m.Name == name && parameters.Length == parameterCount &&
                       parameters.Length > 0 && parameters[0].ParameterType == typeof(Rect);
            });
    }
}
