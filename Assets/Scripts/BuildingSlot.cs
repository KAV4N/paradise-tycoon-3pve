using UnityEngine;
using UnityEngine.Events;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.EnhancedTouch;
using Touch = UnityEngine.InputSystem.EnhancedTouch.Touch;

// [PT3-348] Zmenené: Tap budovy používa rovnakú toleranciu posunu ako kamera.
public class BuildingSlot : MonoBehaviour, IPointerDownHandler, IPointerClickHandler, IDragHandler
{
    [Header("Identity")]
    public string buildingId;

    [Header("Art")]
    public SpriteRenderer art;
    public Sprite builtSprite;
    public Sprite siteSprite;              // leave empty for buildings that start built
    public bool startsBuilt = true;

    [Header("Events")]
    public UnityEvent onBuiltClicked;      // if building comes built from start
    public UnityEvent onSiteClicked;       // if building has to be built later

    bool built;

    // [PT3-348] START
    private int tapPointer;
    private int tapGesture;
    private float tapStarted;
    private bool canTap;

    public void OnPointerDown(PointerEventData eventData)
    {
        canTap = eventData.button == PointerEventData.InputButton.Left &&
            (!EnhancedTouchSupport.enabled || Touch.activeTouches.Count < 2);
        tapPointer = eventData.pointerId;
        tapGesture = MobileCameraController.MultiTouchSequence;
        tapStarted = Time.unscaledTime;
    }

    public void OnDrag(PointerEventData eventData)
    {
        if (eventData.pointerId == tapPointer &&
            (eventData.position - eventData.pressPosition).sqrMagnitude >= MobileCameraController.PanThresholdSquared)
            canTap = false;
    }

    private void OnDisable() => canTap = false;
    // [PT3-348] END

    void Reset() { art = GetComponent<SpriteRenderer>(); }
    void Start() { SetBuilt(startsBuilt); }

    public void SetBuilt(bool value)
    {
        built = value;
        if (art != null) art.sprite = built ? builtSprite : siteSprite;
    }

    public void OnPointerClick(PointerEventData eventData)
    {
        // [PT3-348] Zmenené: Odmietni drag, dlhé podržanie, pinch aj druhé tlačidlo.
        if (!canTap || eventData.pointerId != tapPointer || eventData.button != PointerEventData.InputButton.Left)
            return;
        canTap = false;
        if (tapGesture != MobileCameraController.MultiTouchSequence || Time.unscaledTime - tapStarted > 0.45f ||
            (EnhancedTouchSupport.enabled && Touch.activeTouches.Count >= 2) ||
            (eventData.position - eventData.pressPosition).sqrMagnitude >= MobileCameraController.PanThresholdSquared)
            return;

        if (built) onBuiltClicked.Invoke();
        else onSiteClicked.Invoke();
    }
}
