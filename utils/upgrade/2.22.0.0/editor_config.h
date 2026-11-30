/* Copyright (C) 2005-2026, UNIGINE. All rights reserved.
*
* This file is a part of the UNIGINE 2 SDK.
*
* Your use and / or redistribution of this software in source and / or
* binary form, with or without modification, is subject to: (i) your
* ongoing acceptance of and compliance with the terms and conditions of
* the UNIGINE License Agreement; and (ii) your inclusion of this notice
* in any version of this software that you use or redistribute.
* A copy of the UNIGINE License Agreement is available by contacting
* UNIGINE. at http://unigine.com/
*/


#ifndef __MIGRATION_EDITOR_CONFIG_H__
#define __MIGRATION_EDITOR_CONFIG_H__

namespace EditorConfig
{
	int find_all_files(string files[], string path, int predicate = 0) {

		int _walk_directory(string files[], string path, int predicate) {
			if(!is_dir(path)) {
				Log::error("directory \"%s\" doesn't exist", path);
				return false;
			}

			Dir dir = new Dir(path);
			if(!dir.isOpened()) {
				Log::error("failed to open directory \"%s\"", path);
				delete dir;
				return false;
			}

			forloop(int i = 0; dir.getNumFiles()) {
				string f = dir.getFileName(i);
				if(call(predicate, f)) {
					files.append(f);
				}
			}

			forloop(int i = 0; dir.getNumDirs()) {
				string d = dir.getDirName(i);
				if(!_walk_directory(files, d, predicate)) {
					dir.close();
					delete dir;
					return false;
				}
			}

			dir.close();
			delete dir;
			return true;
		}

		files.clear();

		if (predicate == 0) predicate = [](string _) { return true; };

		return _walk_directory(files, path, predicate);
	}

	// Extension from the first dot: "abc.def.ghi" -> ".def.ghi".
	string getFullExtension(string path)
	{
		string file = basename(path);
		int dot = strchr(file, '.');
		if(dot == -1)
			return "";
		return substr(file, dot);
	}

	// Editor settings live under .editor2/settings/, which skipFile() excludes
	// from the shared walk, so find_all_files() (its own recursion) is what
	// reaches them. Selectivity is by full extension, not by skipFile().
	void processPath(string data_path)
	{
		string files[0] = ();
		find_all_files(files, data_path, [](string f) {
				return matchExtension(EditorConfig::getFullExtension(f), ".buildtool.cfg");
		});
		foreach(string file; files)
			processFile(file);
	}

	void processFile(string file)
	{
		Json json = new Json();
		if(!json.load(file))
		{
			Log::error("failed to load \"%s\"", file);
			delete json;
			return;
		}

		Log::info("upgrading \"%s\"", file);

		string ext = EditorConfig::getFullExtension(file);
		if(extensionCompare(ext, ".buildtool.cfg"))
			Process::buildToolConfig(json);

		json.save(file);
		delete json;
	}

} /* namespace EditorConfig */

#endif /* __MIGRATION_EDITOR_CONFIG_H__ */
