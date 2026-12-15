using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;

public class BoardInput : MonoBehaviour
{
    public static BoardInput Instance { get; private set; }
    [SerializeField] private SlimeSummoner summoner;
    private SlimeUnit selectedUnit;
    private BoardCell selectedCell;
    private SlimeUnit dragUnit;
    private BoardCell dragSource;
    private int dragPointerId;
    private GameObject dragPreview;
    private Camera dragCamera;
    private float dragDepth;
    private Vector3 dragOffset;
    private readonly List<RaycastResult> dropHits = new();

    public SlimeUnit SelectedUnit => selectedUnit;
    public bool IsDragging => dragSource != null;
    public BoardCell DragSource => dragSource;
    private bool CanInteract => isActiveAndEnabled && !PauseManager.IsPaused && Time.timeScale > 0f;

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Debug.LogError("BoardInput은 씬에 하나만 두세요.", this);
            Destroy(this);
            return;
        }
        Instance = this;
    }
    private void Update()
    {
        if (IsDragging && (!CanInteract || !IsValidSource(dragUnit, dragSource))) CancelDrag();
    }
    private bool AllowsCell(BoardCell cell)
    {
        return cell != null && !cell.IsLocked &&
            (!TutorialManager.IsRunning || TutorialManager.Instance.AllowsCell(cell));
    }
    private static bool IsValidSource(SlimeUnit unit, BoardCell cell)
    {
        return unit != null && unit.isActiveAndEnabled && !unit.IsDispatched &&
            cell != null && !cell.IsLocked && unit.CurrentCell == cell && cell.Occupant == unit.gameObject;
    }
    private static SlimeUnit UnitAt(BoardCell cell)
    {
        return cell != null && cell.Occupant != null ? cell.Occupant.GetComponent<SlimeUnit>() : null;
    }

    // 클릭은 선택/이동/자리 교체만 처리합니다.
    public void HandleCellClick(BoardCell cell)
    {
        if (!CanInteract || IsDragging || !AllowsCell(cell)) return;
        if (!IsValidSource(selectedUnit, selectedCell)) ClearSelection();
        SlimeUnit clicked = UnitAt(cell);
        if (selectedUnit == null)
        {
            if (IsValidSource(clicked, cell)) SelectUnit(clicked);
            return;
        }
        if (cell == selectedCell) { ClearSelection(); return; }
        bool completed = cell.IsEmpty ? selectedUnit.TryMoveTo(cell)
            : clicked != null && selectedUnit.TrySwapWith(clicked);
        if (completed) ClearSelection();
    }

    public bool TryBeginDrag(BoardCell source, PointerEventData eventData)
    {
        if (!CanInteract || IsDragging || !AllowsCell(source)) return false;
        SlimeUnit unit = UnitAt(source);
        if (!IsValidSource(unit, source)) return false;
        SelectUnit(unit);
        dragUnit = unit;
        dragSource = source;
        dragPointerId = eventData.pointerId;
        dragCamera = eventData.pressEventCamera != null ? eventData.pressEventCamera : Camera.main;
        var visual = unit.VisualRenderer;
        if (visual != null && visual.sprite != null)
        {
            dragDepth = visual.transform.position.z;
            dragOffset = visual.transform.position - PointerWorld(eventData.position);
            dragPreview = new GameObject("SlimeDragPreview");
            var renderer = dragPreview.AddComponent<SpriteRenderer>();
            renderer.sprite = visual.sprite;
            renderer.sharedMaterial = visual.sharedMaterial;
            renderer.color = new Color(visual.color.r, visual.color.g, visual.color.b, visual.color.a * 0.7f);
            renderer.flipX = visual.flipX;
            renderer.flipY = visual.flipY;
            renderer.sortingLayerID = visual.sortingLayerID;
            renderer.sortingOrder = Mathf.Clamp(visual.sortingOrder + 100, -32768, 32767);
            dragPreview.transform.localScale = visual.transform.lossyScale;
            dragPreview.transform.rotation = visual.transform.rotation;
            dragPreview.transform.position = visual.transform.position;
        }
        return true;
    }
    private Vector3 PointerWorld(Vector2 position)
    {
        if (dragCamera == null) return dragUnit != null ? dragUnit.transform.position : Vector3.zero;
        Ray ray = dragCamera.ScreenPointToRay(position);
        Plane plane = new Plane(Vector3.forward, new Vector3(0f, 0f, dragDepth));
        return plane.Raycast(ray, out float distance) ? ray.GetPoint(distance) : dragUnit.transform.position;
    }
    public void MoveDrag(PointerEventData eventData)
    {
        if (!IsDragging || eventData.pointerId != dragPointerId) return;
        if (!CanInteract || !IsValidSource(dragUnit, dragSource)) { CancelDrag(); return; }
        if (dragPreview != null) dragPreview.transform.position = PointerWorld(eventData.position) + dragOffset;
    }
    public void EndDrag(PointerEventData eventData, bool selectedBeforePress, float minimumPixels, float screenRatio)
    {
        if (!IsDragging || eventData.pointerId != dragPointerId) return;
        var unit = dragUnit;
        var source = dragSource;
        BoardCell destination = null;
        bool blocked = false;
        dropHits.Clear();
        if (EventSystem.current != null)
        {
            EventSystem.current.RaycastAll(eventData, dropHits);
            if (dropHits.Count > 0 && dropHits[0].gameObject != null)
            {
                destination = dropHits[0].gameObject.GetComponentInParent<BoardCell>();
                blocked = destination == null;
            }
        }
        CancelDrag();
        if (!CanInteract || !IsValidSource(unit, source)) return;
        if (destination != null)
        {
            // 다른 칸 위에 놓았다면 아래 방향 드래그여도 판매하지 않습니다.
            if (destination == source || !AllowsCell(source) || !AllowsCell(destination)) return;
            SlimeUnit target = UnitAt(destination);
            bool completed;
            if (destination.IsEmpty) completed = unit.TryMoveTo(destination);
            else if (target == null) return;
            else if (unit.CanMergeWith(target)) completed = unit.TryMergeInto(target);
            else completed = unit.TrySwapWith(target);
            if (completed) ClearSelection();
            return;
        }
        if (blocked || !selectedBeforePress) return;
        Vector2 movement = eventData.position - eventData.pressPosition;
        float threshold = Mathf.Max(minimumPixels, Screen.height * screenRatio);
        bool downward = movement.y <= -threshold && Mathf.Abs(movement.y) >= Mathf.Abs(movement.x) * 1.2f;
        if (downward) TrySwipeSell(unit);
    }

    public void CancelDrag()
    {
        if (dragPreview != null)
        {
            dragPreview.SetActive(false);
            Destroy(dragPreview);
        }
        dragPreview = null;
        dragUnit = null;
        dragSource = null;
        dragCamera = null;
    }
    private void SelectUnit(SlimeUnit unit)
    {
        ClearSelection();
        if (unit == null || unit.CurrentCell == null) return;
        selectedUnit = unit;
        selectedCell = unit.CurrentCell;
        selectedCell.SetSelected(true);
    }
    public void ClearSelection()
    {
        CancelDrag();
        if (selectedCell != null) selectedCell.SetSelected(false);
        selectedUnit = null;
        selectedCell = null;
    }
    public bool TrySwipeSell(SlimeUnit unit)
    {
        if (!CanInteract || summoner == null || unit == null || selectedUnit != unit) return false;
        if (!summoner.TrySell(unit)) return false;
        ClearSelection();
        return true;
    }
    private void OnDisable() { ClearSelection(); }
    private void OnDestroy() { if (Instance == this) Instance = null; }
}
