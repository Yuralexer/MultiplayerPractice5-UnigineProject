using System;
using Unigine;
using MultiplayerPractice.Net;

namespace UnigineApp
{
	internal class AppSystemLogic : SystemLogic
	{
		private float _bootTimer;
		private bool _bootResolved;
		private Engine.BACKGROUND_UPDATE _previousBackgroundUpdate;

		public override bool Init()
		{
			// Keep simulating and sending snapshots when the window loses focus
			// (or is minimized): a listen server must not freeze in the background.
			_previousBackgroundUpdate = Engine.BackgroundUpdate;
			Engine.BackgroundUpdate = Engine.BACKGROUND_UPDATE.BACKGROUND_UPDATE_RENDER_ALWAYS;
			Log.Message($"APP: background update = {Engine.BackgroundUpdate}\n");

			NetworkService.Create();
			return true;
		}

		public override bool Update()
		{
			// A direct executable launch (without -console_command) starts with no world.
			// Give the normal startup path half a second, then open the menu ourselves.
			if (!_bootResolved)
			{
				_bootTimer += Game.IFps;
				if (!string.IsNullOrEmpty(World.Path))
					_bootResolved = true;
				else if (_bootTimer > 0.5f)
				{
					_bootResolved = true;
					Log.Message("APP: мир не задан, открываю Menu\n");
					World.LoadWorld("Menu");
				}
			}

			NetworkService.Instance?.Update(Game.IFps);
			return true;
		}

		public override bool Shutdown()
		{
			NetworkService.Instance?.Stop();
			Engine.BackgroundUpdate = _previousBackgroundUpdate;
			return true;
		}
	}
}
