// Keyboard of the hours grid, spreadsheet style: Tab/Shift+Tab (native), Enter/Shift+Enter down/up, arrows (left/right only at the edge
// of the text or when it is all selected), F2 opens the comment, Escape restores the value. Saving happens on the change event (blur).
function cell(grid, r, c) {
    return grid.querySelector('input.q-hcell[data-r="' + r + '"][data-c="' + c + '"]');
}

function go(target) {
    if (!target) return false;
    target.focus();
    target.select();
    return true;
}

export function attach(grid, dotnet) {
    const onKey = function (e) {
        const t = e.target;
        if (!t.classList || !t.classList.contains('q-hcell')) return;
        const r = Number(t.dataset.r);
        const c = Number(t.dataset.c);
        const len = t.value.length;
        const all = t.selectionStart === 0 && t.selectionEnd === len;
        let next = null;
        switch (e.key) {
            case 'ArrowUp': next = cell(grid, r - 1, c); break;
            case 'ArrowDown': next = cell(grid, r + 1, c); break;
            case 'Enter': next = cell(grid, e.shiftKey ? r - 1 : r + 1, c); break;
            case 'ArrowLeft':
                if (all || t.selectionStart === 0) next = cell(grid, r, c - 1);
                else return;
                break;
            case 'ArrowRight':
                if (all || t.selectionEnd === len) next = cell(grid, r, c + 1);
                else return;
                break;
            case 'F2':
                e.preventDefault();
                dotnet.invokeMethodAsync('OpenCommentFromKey', r, c);
                return;
            case 'Escape':
                if (t.value !== t.dataset.v) {
                    t.value = t.dataset.v || '';
                    t.select();
                    e.preventDefault();
                }
                return;
            default:
                return;
        }
        e.preventDefault();
        if (!go(next) && e.key === 'Enter') {
            // Last row: commit without leaving the grid.
            t.blur();
            t.focus();
            t.select();
        }
    };
    const onFocus = function (e) {
        if (e.target.classList && e.target.classList.contains('q-hcell')) e.target.select();
    };
    grid.addEventListener('keydown', onKey);
    grid.addEventListener('focusin', onFocus);
    return {
        dispose: function () {
            grid.removeEventListener('keydown', onKey);
            grid.removeEventListener('focusin', onFocus);
        }
    };
}

export function setValue(grid, r, c, text) {
    const input = cell(grid, r, c);
    if (input) {
        input.value = text;
        input.dataset.v = text;
    }
}

export function focusCell(grid, r, c) {
    go(cell(grid, r, c));
}
