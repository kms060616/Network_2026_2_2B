using UnityEngine;
using UnityEngine.EventSystems;

[RequireComponent(typeof(SpriteRenderer))]
[RequireComponent(typeof(BoxCollider2D))]
public class BoardCell : MonoBehaviour, IPointerClickHandler, IPointerDownHandler,
    IPointerUpHandler, IBeginDragHandler, IDragHandler, IEndDragHandler
{
    public GameObject Occupant { get; private set; }
    public bool IsEmpty => Occupant == null && !IsLocked;
    public bool IsLocked { get; private set; }
    [SerializeField] private Color selectedColor = new Color(1f, 0.85f, 0.3f);
    private SpriteRenderer cellRenderer;
    private Color originalColor;
    [Header("보드 밖 아래 스와이프 판매")]
    [SerializeField, Min(0f)] private float minimumSwipePixels = 60f;
    [SerializeField, Range(0f, 1f)] private float swipeScreenHeightRatio = 0.08f;
    private bool wasDragged;
    private bool selectedBeforePress;
    private bool pointerHeld;
    private int pressedPointerId = int.MinValue;

    private void Awake()
    {
        cellRenderer = GetComponent<SpriteRenderer>();
        originalColor = cellRenderer.color;
    }
    public bool TryPlaceUnit(GameObject unit)
    {
        if (unit == null || !IsEmpty) return false;
        Occupant = unit;
        unit.transform.position = transform.position;
        return true;
    }
    public void ClearUnit() { Occupant = null; }
    public void SetSelected(bool selected)
    {
        if (cellRenderer == null) return;
        cellRenderer.color = IsLocked ? originalColor * 0.5f : selected ? selectedColor : originalColor;
    }
    public void SetLocked(bool locked) { IsLocked = locked; SetSelected(false); }
    public void OnPointerDown(PointerEventData eventData)
    {
        if (eventData.button != PointerEventData.InputButton.Left || pointerHeld) return;
        var input = BoardInput.Instance;
        if (input == null || input.IsDragging) return;
        pressedPointerId = eventData.pointerId;
        pointerHeld = true;
        wasDragged = false;
        selectedBeforePress = input.SelectedUnit != null && input.SelectedUnit.CurrentCell == this &&
            Occupant == input.SelectedUnit.gameObject;
    }
    public void OnPointerUp(PointerEventData eventData)
    {
        if (eventData.pointerId == pressedPointerId) pointerHeld = false;
    }
    public void OnPointerClick(PointerEventData eventData)
    {
        if (eventData.pointerId != pressedPointerId || wasDragged ||
            eventData.button != PointerEventData.InputButton.Left) return;
        BoardInput.Instance?.HandleCellClick(this);
    }
    public void OnBeginDrag(PointerEventData eventData)
    {
        if (eventData.pointerId != pressedPointerId || eventData.button != PointerEventData.InputButton.Left) return;
        wasDragged = true;
        eventData.eligibleForClick = false;
        BoardInput.Instance?.TryBeginDrag(this, eventData);
    }
    public void OnDrag(PointerEventData eventData) { BoardInput.Instance?.MoveDrag(eventData); }
    public void OnEndDrag(PointerEventData eventData)
    {
        if (eventData.pointerId != pressedPointerId || eventData.button != PointerEventData.InputButton.Left) return;
        eventData.eligibleForClick = false;
        BoardInput.Instance?.EndDrag(eventData, selectedBeforePress, minimumSwipePixels, swipeScreenHeightRatio);
        pointerHeld = false;
    }
    private void OnDisable()
    {
        pointerHeld = false;
        if (BoardInput.Instance != null && BoardInput.Instance.DragSource == this) BoardInput.Instance.CancelDrag();
    }
}
