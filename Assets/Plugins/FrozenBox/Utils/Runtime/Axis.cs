using System;

namespace FrozenBox.Utils
{
    [Serializable]
    public enum Axis
    {
        /// <summary>Vertical == X Axis</summary>
        AxisX = 0,

        /// <summary>Vertical == Y Axis</summary>
        AxisY = 1,

        /// <summary>Vertical == Z Axis</summary>
        AxisZ = 2,
        AxisMinusX,
        AxisMinusY,
        AxisMinusZ,

        /// <summary>Vertical == X Axis</summary>
        Horizontal = AxisX,

        /// <summary>Vertical == Y Axis</summary>
        Vertical = AxisY,

        /// <summary>Vertical == Z Axis</summary>
        Forward = AxisZ
    }
}