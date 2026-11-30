using System.Collections.Generic;
using Unigine;
using Mp.Core.Movement;
using MpVec3 = Mp.Core.Movement.Vec3;

public partial class LevelFromScene : Component
{
	[ShowInEditor]
	[Parameter(Group = "Level", Tooltip = "Высота пола по оси Z")]
	private float floorZ = 0.0f;

	public static Level Current { get; private set; }

	private void Init()
	{
		var boxes = new List<Aabb>();
		Collect(node, boxes);
		try
		{
			Current = new Level(floorZ, boxes);
			Log.Message($"LevelFromScene: боксов {boxes.Count}, пол z={floorZ}\n");
		}
		catch (System.ArgumentException e)
		{
			Log.Error($"LevelFromScene: {e.Message}\n");
			Current = new Level(floorZ, new List<Aabb>());
		}
	}

	private static void Collect(Node parent, List<Aabb> boxes)
	{
		for (int i = 0; i < parent.NumChildren; i++)
		{
			Node child = parent.GetChild(i);
			if (child is Unigine.Object)
			{
				var bb = child.WorldBoundBox;
				boxes.Add(new Aabb(
					new MpVec3(bb.minimum.x, bb.minimum.y, bb.minimum.z),
					new MpVec3(bb.maximum.x, bb.maximum.y, bb.maximum.z)));
			}
			Collect(child, boxes);
		}
	}
}