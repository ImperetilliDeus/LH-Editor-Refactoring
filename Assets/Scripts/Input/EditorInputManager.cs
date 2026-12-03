using System.Collections.Generic;
using UnityEngine;
using TMPro;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

public sealed class EditorInputManager : MonoBehaviour
{
    private static EditorInputManager instance;

    private readonly Dictionary<EditorMode, IEditorModeInputHandler> modeHandlers = new Dictionary<EditorMode, IEditorModeInputHandler>();
    private readonly HashSet<IEditorModeInputHandler> globalHandlers = new HashSet<IEditorModeInputHandler>();
    private readonly List<RaycastResult> uiRaycastResults = new List<RaycastResult>();
    private readonly EditorInputCommandFactory commandFactory = new EditorInputCommandFactory();

    private IEditorInputProvider inputProvider;
    private ModeManager modeManager;

    public static EditorInputManager Instance
    {
        get
        {
            if (instance != null)
            {
                return instance;
            }

            GameObject managerObject = new GameObject(nameof(EditorInputManager));
            instance = managerObject.AddComponent<EditorInputManager>();
            return instance;
        }
    }

    public static bool HasInstance => instance != null;

    public IEditorInputProvider InputProvider => inputProvider;

    private void Awake()
    {
        if (instance != null && instance != this)
        {
            Destroy(gameObject);
            return;
        }

        instance = this;
        inputProvider = new UnityEditorInputProvider();
        DontDestroyOnLoad(gameObject);
        ResolveReferences();
    }

    private void Update()
    {
        ResolveReferences();
        if (modeManager == null || inputProvider == null)
        {
            return;
        }

        EditorInputFrame inputFrame = BuildInputFrame(modeManager.CurrentMode);
        foreach (IEditorModeInputHandler globalHandler in globalHandlers)
        {
            globalHandler?.HandleEditorInput(inputFrame);
        }

        IEditorInputCommand command = commandFactory.CreateCommand(modeManager.CurrentMode, inputFrame, modeHandlers);
        command?.Execute();
    }

    private void OnDestroy()
    {
        if (instance == this)
        {
            instance = null;
        }
    }

    public void RegisterHandler(EditorMode mode, IEditorModeInputHandler handler)
    {
        if (handler == null)
        {
            return;
        }

        modeHandlers[mode] = handler;
    }

    public void UnregisterHandler(EditorMode mode, IEditorModeInputHandler handler)
    {
        if (handler == null)
        {
            return;
        }

        if (modeHandlers.TryGetValue(mode, out IEditorModeInputHandler registeredHandler) && ReferenceEquals(registeredHandler, handler))
        {
            modeHandlers.Remove(mode);
        }
    }

    public void RegisterGlobalHandler(IEditorModeInputHandler handler)
    {
        if (handler == null)
        {
            return;
        }

        globalHandlers.Add(handler);
    }

    public void UnregisterGlobalHandler(IEditorModeInputHandler handler)
    {
        if (handler == null)
        {
            return;
        }

        globalHandlers.Remove(handler);
    }

    private EditorInputFrame BuildInputFrame(EditorMode mode)
    {
        Vector2 pointerScreenPosition = Vector2.zero;
        Vector2 pointerDelta = Vector2.zero;
        bool hasPointer = inputProvider.IsPointerAvailable &&
                          inputProvider.TryGetPointerScreenPosition(out pointerScreenPosition);
        if (hasPointer)
        {
            inputProvider.TryGetPointerDelta(out pointerDelta);
        }

        bool pointerOverUI = hasPointer && inputProvider.IsPointerOverUI(EventSystem.current, uiRaycastResults);
        // Keys typed into a text field are text, not shortcuts: Delete would remove the selected wall or piece and Q/E
        // would turn the piece being placed.
        bool shortcutsEnabled = !IsTextInputFocused();

        return new EditorInputFrame(
            mode,
            hasPointer,
            hasPointer ? pointerScreenPosition : Vector2.zero,
            pointerOverUI,
            inputProvider.WasPointerButtonPressedThisFrame(PointerButton.Left),
            inputProvider.WasPointerButtonReleasedThisFrame(PointerButton.Left),
            inputProvider.IsPointerButtonPressed(PointerButton.Left),
            inputProvider.WasPointerButtonPressedThisFrame(PointerButton.Middle),
            inputProvider.WasPointerButtonReleasedThisFrame(PointerButton.Middle),
            inputProvider.IsPointerButtonPressed(PointerButton.Middle),
            inputProvider.WasPointerButtonPressedThisFrame(PointerButton.Right),
            inputProvider.IsPointerButtonPressed(PointerButton.Right),
            pointerDelta,
            inputProvider.GetScrollDeltaY(),
            // Backspace is not a delete key: it leaks in from text editing in native file dialogs.
            shortcutsEnabled && inputProvider.WasKeyPressedThisFrame(Key.Delete),
            shortcutsEnabled && inputProvider.WasKeyPressedThisFrame(Key.Escape),
            shortcutsEnabled && inputProvider.WasKeyPressedThisFrame(Key.Q),
            shortcutsEnabled && inputProvider.IsKeyPressed(Key.Q),
            shortcutsEnabled && inputProvider.WasKeyPressedThisFrame(Key.E),
            shortcutsEnabled && inputProvider.IsKeyPressed(Key.E));
    }

    private static bool IsTextInputFocused()
    {
        GameObject selected = EventSystem.current != null ? EventSystem.current.currentSelectedGameObject : null;
        if (selected == null)
        {
            return false;
        }

        TMP_InputField textMeshProField = selected.GetComponent<TMP_InputField>();
        if (textMeshProField != null)
        {
            return textMeshProField.isFocused;
        }

        InputField legacyField = selected.GetComponent<InputField>();
        return legacyField != null && legacyField.isFocused;
    }

    private void ResolveReferences()
    {
        if (modeManager == null)
        {
            LayerUtility.ResolveObject(ref modeManager);
        }
    }
}
