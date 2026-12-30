using System.ComponentModel;

namespace GersangStation;

/// <summary>Three independently selectable global client slots.</summary>
internal sealed class ClientSlotSelector : UserControl {
    private readonly CheckBox[] slots = new CheckBox[3];
    private bool restoring;

    public event EventHandler? SelectionChanged;

    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public int SelectedMask {
        get {
            int mask = 0;
            for (int i = 0; i < slots.Length; i++)
                if (slots[i].Checked) mask |= 1 << i;
            return mask;
        }
        set {
            restoring = true;
            try {
                for (int i = 0; i < slots.Length; i++)
                    slots[i].Checked = (value & (1 << i)) != 0;
            } finally { restoring = false; }
        }
    }

    public ClientSlotSelector() {
        TabStop = false;
        AutoScaleMode = AutoScaleMode.Inherit;
        var row = new TableLayoutPanel {
            Dock = DockStyle.Fill, ColumnCount = slots.Length, RowCount = 1, Margin = Padding.Empty
        };
        row.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        for (int i = 0; i < slots.Length; i++) {
            row.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f / slots.Length));
            var slot = slots[i] = new CheckBox {
                Text = $"{i + 1}번", AccessibleName = $"{i + 1}번 클라이언트",
                Appearance = Appearance.Button, TextAlign = ContentAlignment.MiddleCenter,
                Dock = DockStyle.Fill, FlatStyle = FlatStyle.Flat, Margin = Padding.Empty,
                BackColor = Color.White, UseVisualStyleBackColor = false, TabIndex = i
            };
            SetColors(slot);
            slot.CheckedChanged += (_, _) => {
                SetColors(slot);
                if (!restoring) SelectionChanged?.Invoke(this, EventArgs.Empty);
            };
            row.Controls.Add(slot, i, 0);
        }
        Controls.Add(row);
    }

    private static void SetColors(CheckBox slot) {
        var selected = Color.FromArgb(55, 71, 79);
        slot.ForeColor = slot.Checked ? Color.White : selected;
        slot.FlatAppearance.BorderColor = slot.Checked ? Color.FromArgb(84, 110, 122) : Color.FromArgb(176, 190, 197);
        slot.FlatAppearance.CheckedBackColor = selected;
        slot.FlatAppearance.MouseOverBackColor = slot.Checked ? Color.FromArgb(69, 90, 100) : Color.FromArgb(236, 239, 241);
        slot.FlatAppearance.MouseDownBackColor = slot.Checked ? Color.FromArgb(38, 50, 56) : Color.FromArgb(207, 216, 220);
    }
}
