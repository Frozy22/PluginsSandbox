using System;

namespace FrozenBox.Utils.Runtime
{
    [Serializable]
    public enum BoundsCorner
    {
        BackLeftDown,
        BackLeftUp,
        BackRightDown,
        BackRightUp,
        FrontLeftDown,
        FrontLeftUp,
        FrontRightDown,
        FrontRightUp
    }

    [Serializable]
    public enum BoundsAlignment
    {
        LeftDownBack,
        LeftUpBack,
        RightDownBack,
        RightUpBack,
        LeftDownFront,
        LeftUpFront,
        RightDownFront,
        RightUpFront,
        LeftDown,
        LeftUp,
        RightDown,
        RightUp,
        DownBack,
        UpBack,
        DownFront,
        UpFront,
        LeftBack,
        RightBack,
        LeftFront,
        RightFront,
        Back,
        Front,
        Left,
        Right,
        Top,
        Bottom,
        Center
    }
}