using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.EnhancedTouch;
using UnityEngine.UI;
using Touch = UnityEngine.InputSystem.EnhancedTouch.Touch;
using TouchPhase = UnityEngine.InputSystem.TouchPhase;

[RequireComponent(typeof(Camera))]
public class MobileCameraController : MonoBehaviour
{
    [Header("Map Bounds")]
    public SpriteRenderer island;
    public Rect manualBounds = new Rect(-10, -10, 20, 20);

    [Header("Zoom")]
    [Range(0.05f, 0.9f)] public float zoomInLimit = 0.35f;
    public float zoom_offset = 0.1f;
    public float scrollSensitivity = 0.15f;
    public bool startZoomedOut = false;

    [Header("Pan")]
    public float inertiaDamping = 6f;
    [Range(0f, 1f)] public float inertiaStrength = 1f;
    public bool ignoreUI = true;

    private Camera cam;
    private bool dragging;
    private Vector2 lastDragScreenPos;
    private Vector3 velocity;
    private bool pinching;
    private float lastPinchDistance;
    private bool touchBlockedByUI;
    // [PT3-348] Zmenené: Kamera a tap na budovu zdieľajú prah posunu aj informáciu o pinch geste.
    internal static float PanThresholdSquared => Mathf.Pow(Mathf.Max(10f, Screen.height * 0.016f), 2f);
    internal static int MultiTouchSequence { get; private set; }
    private readonly List<RaycastResult> pointerHits = new();
    private bool multipleTouches;
    private bool panStarted;

    void Awake()
    {
        cam = GetComponent<Camera>();
        cam.orthographic = true;
    }

    void OnEnable()
    {
        EnhancedTouchSupport.Enable();
    }

    void OnDisable()
    {
        EnhancedTouchSupport.Disable();
    }

    void Start()
    {
        if (startZoomedOut)
            cam.orthographicSize = GetMaxZoom();

        ApplyLimits();
    }

    void Update()
    {
        int touchCount = Touch.activeTouches.Count;

        if (touchCount >= 2)
        {
            if (!multipleTouches) MultiTouchSequence++;
            multipleTouches = true;
            dragging = false;
            HandlePinch();
        }
        else if (touchCount == 1)
        {
            if (multipleTouches && Touch.activeTouches[0].phase != TouchPhase.Began)
                touchBlockedByUI = ignoreUI && IsOverUI(Touch.activeTouches[0].screenPosition);
            multipleTouches = false;
            pinching = false;
            HandleTouchDrag(Touch.activeTouches[0]);
        }
        else
        {
            multipleTouches = false;
            pinching = false;
            HandleMouse();
        }
    }

    void LateUpdate()
    {
        if (!dragging && !pinching && velocity.sqrMagnitude > 0.0001f)
        {
            transform.position += velocity * Time.deltaTime;
            velocity = Vector3.Lerp(velocity, Vector3.zero, inertiaDamping * Time.deltaTime);
        }

        ApplyLimits();
    }

    void HandleTouchDrag(Touch t)
    {
        switch (t.phase)
        {
            case TouchPhase.Began:
                touchBlockedByUI = ignoreUI && IsOverUI(t.screenPosition);
                if (touchBlockedByUI) return;
                BeginDrag(t.screenPosition);
                break;

            case TouchPhase.Moved:
            case TouchPhase.Stationary:
                if (touchBlockedByUI) return;
                if (!dragging) BeginDrag(t.screenPosition);
                Drag(t.screenPosition);
                break;

            case TouchPhase.Ended:
            case TouchPhase.Canceled:
                dragging = false;
                touchBlockedByUI = false;
                break;
        }
    }

    void HandlePinch()
    {
        Touch t0 = Touch.activeTouches[0];
        Touch t1 = Touch.activeTouches[1];

        float distance = Vector2.Distance(t0.screenPosition, t1.screenPosition);
        Vector2 center = (t0.screenPosition + t1.screenPosition) * 0.5f;

        if (!pinching)
        {
            if (ignoreUI && (IsOverUI(t0.screenPosition) || IsOverUI(t1.screenPosition))) return;

            pinching = true;
            lastPinchDistance = distance;
            velocity = Vector3.zero;
            return;
        }

        if (distance < 1f || lastPinchDistance < 1f) return;

        float ratio = lastPinchDistance / distance;
        ZoomAt(center, cam.orthographicSize * ratio);
        lastPinchDistance = distance;
    }

    void HandleMouse()
    {
#if UNITY_EDITOR || UNITY_STANDALONE
        Mouse mouse = Mouse.current;
        if (mouse == null)
        {
            dragging = false;
            return;
        }

        Vector2 mousePos = mouse.position.ReadValue();

        float rawScroll = mouse.scroll.ReadValue().y;
        float scroll = Mathf.Abs(rawScroll) > 0.01f ? Mathf.Sign(rawScroll) : 0f;
        if (Mathf.Abs(scroll) > 0.01f && !(ignoreUI && IsOverUI(mousePos)))
        {
            float newSize = cam.orthographicSize * (1f - scroll * scrollSensitivity);
            ZoomAt(mousePos, newSize);
        }

        if (mouse.leftButton.wasPressedThisFrame)
        {
            touchBlockedByUI = ignoreUI && IsOverUI(mousePos);
            if (!touchBlockedByUI) BeginDrag(mousePos);
        }
        else if (mouse.leftButton.isPressed && dragging)
        {
            Drag(mousePos);
        }
        else if (mouse.leftButton.wasReleasedThisFrame)
        {
            dragging = false;
            touchBlockedByUI = false;
        }
#else
        dragging = false;
#endif
    }

    void BeginDrag(Vector2 screenPos)
    {
        dragging = true;
        panStarted = false;
        lastDragScreenPos = screenPos;
        velocity = Vector3.zero;
    }

    void Drag(Vector2 screenPos)
    {
        if (!panStarted)
        {
            if ((screenPos - lastDragScreenPos).sqrMagnitude < PanThresholdSquared) return;
            panStarted = true;
        }

        Vector3 before = cam.ScreenToWorldPoint(lastDragScreenPos);
        Vector3 after = cam.ScreenToWorldPoint(screenPos);
        Vector3 delta = before - after;
        delta.z = 0f;

        transform.position += delta;
        lastDragScreenPos = screenPos;

        if (Time.deltaTime > 0f)
        {
            Vector3 instantVelocity = delta / Time.deltaTime;
            velocity = Vector3.Lerp(velocity, instantVelocity * inertiaStrength, 0.5f);
        }
    }

    void ZoomAt(Vector2 screenPoint, float targetSize)
    {
        Vector3 before = cam.ScreenToWorldPoint(screenPoint);

        cam.orthographicSize = Mathf.Clamp(targetSize, GetMinZoom(), GetMaxZoom());

        Vector3 after = cam.ScreenToWorldPoint(screenPoint);
        Vector3 shift = before - after;
        shift.z = 0f;
        transform.position += shift;

        ApplyLimits();
    }

    Bounds GetMapBounds()
    {
        if (island != null)
            return island.bounds;

        return new Bounds(manualBounds.center, manualBounds.size);
    }

    float GetMaxZoom()
    {
        Bounds b = GetMapBounds();
        float maxByHeight = b.extents.y + zoom_offset;
        float maxByWidth = (b.extents.x + zoom_offset) / cam.aspect;
        return Mathf.Min(maxByHeight, maxByWidth);
    }

    float GetMinZoom()
    {
        return GetMaxZoom() * zoomInLimit;
    }

    void ApplyLimits()
    {
        cam.orthographicSize = Mathf.Clamp(cam.orthographicSize, GetMinZoom(), GetMaxZoom());

        Bounds b = GetMapBounds();
        float halfH = cam.orthographicSize;
        float halfW = halfH * cam.aspect;

        float minX = b.min.x + halfW;
        float maxX = b.max.x - halfW;
        float minY = b.min.y + halfH;
        float maxY = b.max.y - halfH;

        Vector3 p = transform.position;
        p.x = (minX > maxX) ? b.center.x : Mathf.Clamp(p.x, minX, maxX);
        p.y = (minY > maxY) ? b.center.y : Mathf.Clamp(p.y, minY, maxY);
        transform.position = p;
    }

    // [PT3-348] Zmenené: Raycast rozlišuje Canvas od kolízie budovy na mape.
    bool IsOverUI(Vector2 position)
    {
        var eventSystem = EventSystem.current;
        if (eventSystem == null) return false;
        eventSystem.RaycastAll(new PointerEventData(eventSystem) { position = position }, pointerHits);
        return pointerHits.Count > 0 && pointerHits[0].module is GraphicRaycaster;
    }

#if UNITY_EDITOR
    void OnDrawGizmosSelected()
    {
        Bounds b = island != null ? island.bounds : new Bounds(manualBounds.center, manualBounds.size);
        Gizmos.color = Color.yellow;
        Gizmos.DrawWireCube(b.center, b.size);
    }
#endif
}
