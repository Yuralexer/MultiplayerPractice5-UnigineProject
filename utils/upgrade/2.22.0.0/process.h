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

#ifndef __MIGRATION_PROCESS_H__
#define __MIGRATION_PROCESS_H__

#include <utils.h>

namespace Process
{
	/******************************************************************************\
	*
	* Path
	*
	\******************************************************************************/
	void processPath(string data_path)
	{
	}

	/******************************************************************************\
	*
	* Materials
	*
	\******************************************************************************/
	void material(Material m)
	{
		// Migrate "overlap" option to "transparent_order"
		// overlap=true  -> transparent_order=2 (After Post Effects)
		// overlap=false -> removed (Before SSR is default)
		if (m.hasOption("overlap"))
		{
			string overlap_val = m.getOption("overlap");
			if (overlap_val == "true" || overlap_val == "1")
				m.setOption("transparent_order", "2");
			m.removeOption("overlap");
		}

		m.renameState("transparent_material_mask", "transparent_surface_id");

		// material_mask was 24-bit, bits 24..31 held the feature bits and were masked out on compare;
		// the mask widget never cleared them from the 0xffffffff default, so drop them for the 32-bit mask
		if (m.hasParameter("material_mask"))
		{
			int material_mask = int(m.getParameterValue("material_mask"));
			if (((material_mask >> 24) & 0xFF) == 0xFF && material_mask != -1)
				m.setParameterValue("material_mask", string(material_mask & 0x00FFFFFF));
		}

		if (m.hasParameter("material_backface_mask"))
		{
			int backface_mask = int(m.getParameterValue("material_backface_mask"));
			if (((backface_mask >> 24) & 0xFF) == 0xFF && backface_mask != -1)
				m.setParameterValue("material_backface_mask", string(backface_mask & 0x00FFFFFF));
		}
	}

	/******************************************************************************\
	*
	* MaterialGraphs
	*
	\******************************************************************************/
	void materialGraph(MaterialGraph graph)
	{
		// Migrate "overlap" to "transparent_order" in .mgraph material settings
		Json material_json = graph.json.getChild("material");
		if (material_json != NULL)
		{
			Json overlap_json = material_json.getChild("overlap");
			if (overlap_json != NULL)
			{
				int overlap_val = overlap_json.getBool();
				if (overlap_val)
					jsonSetInt(material_json, "transparent_order", 2); // After Post Effects
				material_json.removeChild("overlap");
			}

			jsonRenameChild(material_json, "material_mask_write", "surface_id_write");
		}

		foreach(MaterialGraphNode node; graph.nodes)
		{
			materialNode(node);
		}
	}

	void materialNode(MaterialGraphNode node)
	{
	}

	/******************************************************************************\
	*
	* Property
	*
	\******************************************************************************/
	void propertyFile(Xml xml)
	{
	}

	void property(Properties::Property p)
	{
	}

	/******************************************************************************\
	*
	* Nodes
	*
	\******************************************************************************/
	void node(Xml xml)
	{
		int type_arg_id = xml.findArg("type");
		if (type_arg_id == -1)
			return;

		string node_type = xml.getArgValue(type_arg_id);

		if (node_type == "LightWorld")
		{
			xmlRenameChild(xml, "shadow_filter_min", "shadow_filter_far");

			Xml borders_xml = xmlGetChild(xml, "shadow_cascade_borders");
			if (borders_xml != NULL)
			{
				int MAX_NUM_CASCADES = 16;
				float borders[0] = ();
				borders_xml.getFloatArrayData(borders);

				// skip the already upgraded arrays that hold the full set of borders
				if (borders.size() > 0 && borders.size() < MAX_NUM_CASCADES - 1)
				{
					// old files store borders scaled by the last used cascade border
					Xml num_cascades_xml = xmlGetChild(xml, "num_shadow_cascades");
					int num_cascades = num_cascades_xml != NULL ? num_cascades_xml.getIntData() : 4;
					if (num_cascades > 0 && num_cascades - 1 < borders.size())
					{
						float scale = borders[num_cascades - 1];
						if (scale > 0.0f && scale != 1.0f)
						{
							for (int i = 0; i < borders.size(); i++)
								borders[i] = min(borders[i] / scale, 1.0f);
						}
					}

					// 16 shadow cascades instead of 4, extend the borders for the new cascades
					// like the defaults in LightWorld.cpp: double the last border, saturated to 1
					for (int i = borders.size(); i < MAX_NUM_CASCADES - 1; i++)
						borders.append(min(borders[i - 1] * 2.0f, 1.0f));

					borders_xml.setFloatArrayData(borders);
				}
			}
		}

		if (node_type == "LightVoxelProbe")
			xmlDeleteChild(xml, "bake_visibility_environment_probe");

		if (node_type == "LightEnvironmentProbe")
			xmlDeleteChild(xml, "render_above_voxel_probes");

		if (node_type == "ObjectWaterGlobal")
		{
			// 0 - waves, 1 - layers, 2 - beauforts
			Xml waves_mode_xml = xmlGetChild(xml, "waves_mode");
			int waves_mode = waves_mode_xml != NULL ? waves_mode_xml.getIntData() : 1;
			if (waves_mode == 2)
			{
				xmlDeleteChild(xml, "reflection_roughness");
			} else
			{
				string beaufort_node_id_to_roughness[] = (
					"1484284263": 0,
					"1637597839": 0.0625,
					"753232669": 0.125,
					"1437532084": 0.1875,
					"1831918994": 0.25,
					"1510867029": 0.3125,
					"946098150": 0.375,
					"211365532": 0.4375,
					"722664649": 0.5,
					"1788622199": 0.5625,
					"1901269298": 0.625,
					"1728810914": 0.6875,
					"1457684626": 0.75,
				);

				float roughness = 0.075f;
				string node_id = xmlGetArg(xml, "id");
				if (beaufort_node_id_to_roughness.check(node_id))
					roughness = beaufort_node_id_to_roughness[node_id];

				int num = xml.findChild("reflection_roughness");
				if(num != -1)
					xml.getChild(num).setFloatData(roughness);
			}
		}
	}

	void surfaceProperty(Xml xml_surface, Xml xml_prop, Properties::Property prop)
	{
	}

	/******************************************************************************\
	*
	* Bodies
	*
	\******************************************************************************/
	void body(Xml xml)
	{
	}

	/******************************************************************************\
	*
	* Shapes
	*
	\******************************************************************************/
	void shape(Xml xml)
	{
		// Shape::continuous is now always saved; add it where the old format omitted it
		// (ShapeSphere/ShapeCapsule default to true, other shapes to false)
		if (!xml.isArg("continuous"))
		{
			string type = xmlGetArg(xml, "type");
			string continuous = (type == "ShapeSphere" || type == "ShapeCapsule") ? "1" : "0";

			// keep the engine save order: type, id, enabled, continuous, name
			if (xml.isArg("name"))
			{
				string name = xmlGetArg(xml, "name");
				xml.removeArg("name");
				xml.setArg("continuous", continuous);
				xml.setArg("name", name);
			} else
				xml.setArg("continuous", continuous);
		}
	}

	/******************************************************************************\
	*
	* Joints
	*
	\******************************************************************************/
	void joint(Xml xml)
	{
	}

	/******************************************************************************\
	*
	* Render
	*
	\******************************************************************************/
	void render(Xml xml)
	{
		xmlDeleteChild(xml, "render_shadows_penumbra_max_radius_world");
		xmlDeleteChild(xml, "render_shadows_penumbra_max_radius_omni");
		xmlDeleteChild(xml, "render_shadows_penumbra_max_radius_proj");

		Xml xml_new = new Xml();
		string path_render = pathname(replace(__FILE__, "\\", "/")) + "render.xml";
		if(xml_new.load(path_render))
		{
			for(int i = 0; i < xml.getNumChildren(); i++)
			{
				Xml x = xml.getChild(i);

				if (xml_new.findChild(x.getName()) != -1)
					continue;
				delete xml.removeChild(x);
				i--;
			}

			xmlMergeChildren(xml_new, xml);
		}
		delete xml_new;
	}

	/******************************************************************************\
	*
	* Sound
	*
	\******************************************************************************/
	void sound(Xml xml)
	{
	}

	/******************************************************************************\
	*
	* Physics
	*
	\******************************************************************************/
	void physics(Xml xml)
	{
	}

	/******************************************************************************\
	*
	* World
	*
	\******************************************************************************/
	void world(Xml xml)
	{
	}

	/******************************************************************************\
	*
	* Track
	*
	\******************************************************************************/
	void track(Xml xml)
	{
		// Migrate "material.overlap" track to "material.transparent_order"
		// overlap key values: 0 (false) -> 0 (BEFORE_SSR), 1 (true) -> 2 (AFTER_POST)
		for (int i = 0; i < xml.getNumChildren(); i++)
		{
			Xml param = xml.getChild(i);
			if (!param.isArg("type"))
				continue;
			if (param.getArg("type") != "material.overlap")
				continue;

			param.setArg("type", "material.transparent_order");

			for (int j = 0; j < param.getNumChildren(); j++)
			{
				Xml key = param.getChild(j);
				string key_data = key.getData();
				if (strlen(key_data) > 0 && key.getIntData() != 0)
					key.setData("2");
			}
		}
	}

	/******************************************************************************\
	*
	* Meta
	*
	\******************************************************************************/
	void meta(Xml xml, string file_name)
	{
		// RuntimeLinkType::Unknown was renumbered -1 -> 3 (now named Custom).
		Xml runtimes_xml = xml.getChild("runtimes");
		if (runtimes_xml == NULL)
			return;

		int num_runtimes = runtimes_xml.getNumChildren();
		for (int i = 0; i < num_runtimes; i++)
		{
			Xml runtime_xml = runtimes_xml.getChild(i);
			if (!runtime_xml.isArg("link"))
				continue;
			if (runtime_xml.getArg("link") == "-1")
				runtime_xml.setArg("link", "3");
		}
	}

	/******************************************************************************\
	*
	* AppProjection
	*
	\******************************************************************************/
	void projectionBinary(string file_name)
	{
	}

	void projection(Xml xml)
	{
	}

	/******************************************************************************\
	*
	* Syncker
	*
	\******************************************************************************/
	void synckerBinary(string file_name)
	{
	}

	void syncker(Xml xml)
	{
	}

	/******************************************************************************\
	*
	* Configs
	*
	\******************************************************************************/
	void configBoot(Xml xml)
	{
	}

	void configEditorBoot(Xml xml)
	{
		// Preloading render materials for the whole project costs the editor tens of seconds
		// of startup, while they are created on demand anyway.
		int console_id = xml.findChild("console");
		if (console_id != -1)
			xmlSetChildValue(xml.getChild(console_id), "materials_preload", "0");
	}

	void configControls(Xml xml)
	{
	}

	void configUser(Xml xml)
	{
	}

	void configGlobal(Xml xml)
	{
		// Render parameter labels used to be the element tag; move each into a "name" attribute
		// under a fixed <parameter> tag so a label with a space no longer breaks the XML.
		Xml render = xml.getChild("render");
		if (render == NULL)
			return;
		Xml parameters = render.getChild("parameters");
		if (parameters == NULL)
			return;

		for (int i = 0; i < parameters.getNumChildren(); i++)
		{
			Xml param = parameters.getChild(i);
			if (param.getName() == "parameter" && param.isArg("name"))
				continue;
			string label = param.getName();
			param.setName("parameter");
			param.setArg("name", label);
		}
	}

	/******************************************************************************\
	*
	* Editor's hotkey preset
	*
	\******************************************************************************/
	void editorHotkeyPreset(Json json)
	{
	}

	/******************************************************************************\
	*
	* Umounts
	*
	\******************************************************************************/
	void umount(Json json)
	{
	}

	/******************************************************************************\
	*
	* Anims
	*
	\******************************************************************************/
	void anim(string file)
	{
	}

	/******************************************************************************\
	*
	* Meshes
	*
	\******************************************************************************/
	void mesh(string file)
	{
	}

	/******************************************************************************\
	*
	* Editor config
	*
	\******************************************************************************/
	void buildToolConfig(Json json)
	{
		// *.seq joined the default include wildcards. Defaults only seed new configs,
		// so patch saved lists — otherwise builds silently drop sequences.
		Json delete_unused = json.getChild("delete_unused");
		if(delete_unused == NULL)
			return;
		Json wildcards = delete_unused.getChild("wildcards");
		if(wildcards == NULL)
			return; // no saved list — the editor falls back to defaults, which have *.seq
		forloop(int i = 0; wildcards.getNumChildren())
		{
			Json pattern = wildcards.getChild(i).getChild("pattern");
			if(pattern != NULL && pattern.getString() == "*.seq")
				return;
		}
		Json item = wildcards.addChild("");
		jsonSetString(item, "pattern", "*.seq");
		jsonSetBool(item, "source", 1);
		jsonSetBool(item, "primary", 0);
	}

	/******************************************************************************\
	*
	* Sandworm
	*
	\******************************************************************************/
	void sworm(Json json)
	{
	}
}

#endif /* __MIGRATION_PROCESS_H__ */
