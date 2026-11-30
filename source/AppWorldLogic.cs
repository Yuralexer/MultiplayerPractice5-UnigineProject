using System;
using Unigine;
using MultiplayerPractice.Game;

namespace UnigineApp
{
	internal class AppWorldLogic : WorldLogic
	{
		private MenuScene _menu;
		private ArenaScene _arena;

		public override bool Init()
		{
			string worldName = System.IO.Path.GetFileNameWithoutExtension(World.Path);
			Log.Message($"APP: загрузка мира '{worldName}'\n");

			if (string.Equals(worldName, "Menu", StringComparison.OrdinalIgnoreCase))
			{
				_menu = new MenuScene();
				_menu.Init();
			}
			else if (string.Equals(worldName, "Arena", StringComparison.OrdinalIgnoreCase))
			{
				_arena = new ArenaScene();
				_arena.Init();
			}
			else
			{
				Log.Warning($"APP: для мира '{worldName}' нет сценария\n");
			}
			return true;
		}

		public override bool Update()
		{
			_menu?.Update();
			_arena?.Update();
			return true;
		}

		public override bool Shutdown()
		{
			_menu?.Shutdown();
			_arena?.Shutdown();
			_menu = null;
			_arena = null;
			return true;
		}
	}
}
