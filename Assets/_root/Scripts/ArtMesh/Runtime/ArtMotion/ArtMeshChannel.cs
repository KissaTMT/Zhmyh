namespace _root.Scripts.ArtMesh.Runtime.ArtMotion
{
    /// <summary>
    /// Канал клипа. Время кривой — доля цикла, 0…1.
    /// RootBob и HeadBob — метры в осях корня, остальные каналы — градусы.
    /// TieSwing качает галстук в плоскости карточки. Глубина Z не меняется.
    /// </summary>
    public enum ArtMeshChannel
    {
        RootBob = 0,
        BodyRoll = 1,
        BodyPitch = 2,
        HeadNod = 3,
        HeadBob = 4,
        LeftHip = 5,
        LeftKnee = 6,
        RightHip = 7,
        RightKnee = 8,
        LeftArm = 9,
        LeftElbow = 10,
        RightArm = 11,
        RightElbow = 12,
        TailSway = 13,
        TieSwing = 14
    }
}
