using UnityEngine;
using UnityEngine.UIElements;

public partial class DiagonalResizeManipulator : PointerManipulator
{
    private void PointerDownHandler(PointerDownEvent evt) {
        if(evt.button == 0) {
            _startMousePosition = evt.position;

            if(_root.resolvedStyle.width != 0) {
                _originalWidth = Mathf.Clamp(_root.resolvedStyle.width, _minWidth, _maxWidth);
                _originalHeight = Mathf.Clamp(_root.resolvedStyle.height, _minHeight, _maxHeight);
            }

            target.CapturePointer(evt.pointerId);   
        }
        evt.StopPropagation();
    }

    private void PointerMoveHandler(PointerMoveEvent evt) {
        if(target.HasPointerCapture(evt.pointerId)) {
            Vector2 pointerDelta = new Vector2(evt.position.x, evt.position.y) - _startMousePosition;
            _root.style.width = Mathf.Clamp(_originalWidth + pointerDelta.x, _minWidth, _maxWidth);

            float yDiff = Mathf.Clamp(_originalHeight - pointerDelta.y, _minHeight, _maxHeight);
            if(_snap) {
                float snappedY = yDiff - yDiff % _snapSize;
                // Snap rounds down (and adds the offset), so re-clamp to keep the result inside [min, max].
                _root.style.height = Mathf.Clamp(snappedY + _snapOffset, _minHeight, _maxHeight);
            } else {
                _root.style.height = yDiff;
            }
        }
        evt.StopPropagation();
    }

    private void PointerUpHandler(PointerUpEvent evt) {
        if(target.HasPointerCapture(evt.pointerId)) {
            target.ReleasePointer(evt.pointerId);
        }
        evt.StopPropagation();
    }

    public void SnapSize() {
        /* Initial snap */
        float snappedY = _minHeight - _minHeight % _snapSize;
        float position =  snappedY + _snapOffset;
        _root.style.height = position;
    }
}
