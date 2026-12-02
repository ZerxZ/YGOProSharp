task("pack-android")
    set_category("plugin")
    set_menu {
        usage = "xmake pack-android [options]",
        description = "Build and package ocgcore for Android (.aar with Prefab v2 + jniLibs .zip).",
        options = {
            {nil, "ndk", "kv", nil, "Set Android NDK directory (defaults to ANDROID_NDK_LATEST_HOME / ANDROID_NDK_HOME)."},
            {nil, "sdkver", "kv", "21", "Set Android NDK API level (default: 21)."},
            {nil, "abis", "kv", "arm64-v8a,armeabi-v7a,x86_64,x86", "Comma-separated Android ABIs to build/package."},
            {"m", "mode", "kv", "release", "Build mode: release or debug (default: release)."},
            {"o", "out", "kv", nil, "Output directory for packaged Android artifacts (default: ../artifacts/android)."},
            {nil, "libroot", "kv", nil, "Override native lib root directory containing android-*/libocgcore.so."},
            {nil, "pkgver", "kv", "0.1.0", "Package version written into Prefab metadata (default: 0.1.0)."},
            {nil, "skip-build", "k", nil, "Package existing lib/android-*/libocgcore.so without invoking NDK compilation."}
        }
    }
    on_run(function ()
        import("core.base.option")
        import("devel.git")
        import("utils.archive")

        local abi_specs = {
            ["arm64-v8a"]   = { rid = "android-arm64", elf_class = 2, e_machine = 183 },
            ["armeabi-v7a"] = { rid = "android-arm",   elf_class = 1, e_machine = 40  },
            ["x86_64"]      = { rid = "android-x64",   elf_class = 2, e_machine = 62  },
            ["x86"]         = { rid = "android-x86",   elf_class = 1, e_machine = 3   }
        }

        local function detect_ndk()
            local explicit = option.get("ndk")
            if explicit and #explicit > 0 and os.isdir(explicit) then
                return path.translate(explicit)
            end
            for _, env_name in ipairs({"ANDROID_NDK_LATEST_HOME", "ANDROID_NDK_HOME", "ANDROID_NDK_ROOT", "NDK_ROOT"}) do
                local v = os.getenv(env_name)
                if v and #v > 0 and os.isdir(v) then
                    return path.translate(v)
                end
            end
            for _, sdk_env in ipairs({"ANDROID_HOME", "ANDROID_SDK_ROOT"}) do
                local sdk_dir = os.getenv(sdk_env)
                if sdk_dir and #sdk_dir > 0 and os.isdir(path.join(sdk_dir, "ndk")) then
                    local ndks = os.dirs(path.join(sdk_dir, "ndk", "*"))
                    table.sort(ndks)
                    if #ndks > 0 then
                        return path.translate(ndks[#ndks])
                    end
                end
            end
            return nil
        end

        local function verify_elf_shared_lib(so_path, abi, spec)
            local f = io.open(so_path, "rb")
            if not f then
                raise("Cannot open native library: " .. so_path)
            end
            local header = f:read(20)
            f:close()
            if not header or #header < 20 then
                raise(string.format("Invalid ELF binary for %s (%s): file too small.", abi, so_path))
            end
            local b1, b2, b3, b4, ei_class, ei_data = header:byte(1, 6)
            if b1 ~= 0x7F or b2 ~= 0x45 or b3 ~= 0x4C or b4 ~= 0x46 then
                raise(string.format("Invalid ELF magic for %s (%s).", abi, so_path))
            end
            if ei_class ~= spec.elf_class then
                raise(string.format("ELF class mismatch for %s (%s): expected %d, got %d.", abi, so_path, spec.elf_class, ei_class))
            end
            if ei_data ~= 1 then
                raise(string.format("Unexpected endianness in %s (%s): expected little-endian.", abi, so_path))
            end
            local e_type = header:byte(17) + header:byte(18) * 256
            local e_machine = header:byte(19) + header:byte(20) * 256
            if e_type ~= 3 then
                raise(string.format("ELF type mismatch for %s (%s): expected ET_DYN (3), got %d.", abi, so_path, e_type))
            end
            if e_machine ~= spec.e_machine then
                raise(string.format("ELF architecture mismatch for %s (%s): expected e_machine=%d, got %d.", abi, so_path, spec.e_machine, e_machine))
            end
        end

        local function pack_zip_from_dir(stage_dir, target_file)
            local abs_target = path.absolute(target_file)
            local parent_dir = path.directory(abs_target)
            os.mkdir(parent_dir)
            os.rm(abs_target)

            local temp_zip = path.join(parent_dir, "_tmp_" .. path.basename(abs_target) .. ".zip")
            os.rm(temp_zip)

            local entries = {}
            for _, p in ipairs(os.filedirs(path.join(stage_dir, "*"))) do
                table.insert(entries, path.filename(p))
            end
            archive.archive(temp_zip, entries, {
                curdir = stage_dir,
                recurse = true,
                extension = ".zip"
            })
            if not os.isfile(temp_zip) then
                raise("Failed to create archive: " .. abs_target)
            end
            os.mv(temp_zip, abs_target)
        end

        local project_dir = os.projectdir()
        local lib_root = path.absolute(option.get("libroot") or path.join(project_dir, "lib"))
        local out_dir = path.absolute(option.get("out") or path.join(project_dir, "..", "artifacts", "android"))
        local sdkver = tostring(option.get("sdkver") or "21")
        local mode = tostring(option.get("mode") or "release")
        local pkgver = tostring(option.get("pkgver") or "0.1.0")
        local skip_build = option.get("skip-build")

        local requested_abis = {}
        local raw_abis = tostring(option.get("abis") or "arm64-v8a,armeabi-v7a,x86_64,x86")
        for item in raw_abis:gmatch("[^,%s]+") do
            if not abi_specs[item] then
                raise("Unsupported Android ABI '" .. item .. "'. Supported: arm64-v8a, armeabi-v7a, x86_64, x86.")
            end
            table.insert(requested_abis, item)
        end
        if #requested_abis == 0 then
            raise("At least one Android ABI must be specified.")
        end

        if not skip_build then
            local ndk_dir = detect_ndk()
            if not ndk_dir then
                raise("Android NDK not found. Pass --ndk=<path>, set ANDROID_NDK_HOME, or use --skip-build to package existing lib/android-*/libocgcore.so.")
            end
            print("Using Android NDK: %s (API %s, mode=%s)", ndk_dir, sdkver, mode)

            for _, abi in ipairs(requested_abis) do
                print(">> Building ocgcore for Android ABI: %s (%s)", abi, abi_specs[abi].rid)
                os.execv("xmake", {
                    "f", "-c",
                    "-P", project_dir,
                    "-p", "android",
                    "-a", abi,
                    "-m", mode,
                    "--ndk=" .. ndk_dir,
                    "--ndk_sdkver=" .. sdkver,
                    "-y"
                })
                os.execv("xmake", {"build", "-P", project_dir, "ocgcore"})
            end
        end

        -- Collect and validate built libocgcore.so files
        local packaged_abis = {}
        for _, abi in ipairs(requested_abis) do
            local spec = abi_specs[abi]
            local so_path = path.join(lib_root, spec.rid, "libocgcore.so")
            if os.isfile(so_path) then
                verify_elf_shared_lib(so_path, abi, spec)
                table.insert(packaged_abis, { abi = abi, rid = spec.rid, so_path = so_path })
            elseif not skip_build then
                raise(string.format("Expected built output missing for %s: %s", abi, so_path))
            end
        end

        if #packaged_abis == 0 then
            raise("No lib/android-*/libocgcore.so binaries found under " .. lib_root .. ". Build with Android NDK first or check --libroot.")
        end

        -- Ensure C/C++ public headers (ocgapi.h, card_data.h, common.h) are available for Prefab & jniLibs include/
        local ocg_dir = path.join(project_dir, "ygopro-core")
        if not os.isfile(path.join(ocg_dir, "ocgapi.h")) then
            print("Cloning Fluorohydride/ygopro-core headers for Android package...")
            git.clone("https://github.com/Fluorohydride/ygopro-core.git", {
                outputdir = ocg_dir,
                depth = 1
            })
        end

        local work_root = path.join(out_dir, "_staging")
        os.rm(work_root)
        os.mkdir(out_dir)

        -- 1. Stage jniLibs + include bundle
        local jni_stage = path.join(work_root, "jnilibs")
        os.mkdir(path.join(jni_stage, "include"))
        for _, hdr in ipairs({"ocgapi.h", "card_data.h", "common.h"}) do
            local hdr_src = path.join(ocg_dir, hdr)
            if os.isfile(hdr_src) then
                os.cp(hdr_src, path.join(jni_stage, "include", hdr))
            end
        end
        for _, item in ipairs(packaged_abis) do
            local abi_dir = path.join(jni_stage, "jniLibs", item.abi)
            os.mkdir(abi_dir)
            os.cp(item.so_path, path.join(abi_dir, "libocgcore.so"))
        end

        local jnilibs_zip = path.join(out_dir, "ocgcore-android-jnilibs.zip")
        pack_zip_from_dir(jni_stage, jnilibs_zip)

        -- 2. Stage Android Archive (.aar) with jni/<abi>/libocgcore.so + Prefab v2 module
        local aar_stage = path.join(work_root, "aar")
        local jar_stage = path.join(work_root, "classes_jar")
        os.mkdir(aar_stage)
        os.mkdir(path.join(jar_stage, "META-INF"))

        io.writefile(path.join(jar_stage, "META-INF", "MANIFEST.MF"), "Manifest-Version: 1.0\r\nCreated-By: YGOProSharp.Native\r\n\r\n")
        pack_zip_from_dir(jar_stage, path.join(aar_stage, "classes.jar"))

        io.writefile(path.join(aar_stage, "AndroidManifest.xml"), string.format([[<?xml version="1.0" encoding="utf-8"?>
<manifest xmlns:android="http://schemas.android.com/apk/res/android"
    package="io.ygoprosharp.ocgcore">
    <uses-sdk android:minSdkVersion="%s" />
</manifest>
]], sdkver))

        local prefab_root = path.join(aar_stage, "prefab")
        local prefab_mod = path.join(prefab_root, "modules", "ocgcore")
        os.mkdir(path.join(prefab_mod, "include"))

        io.writefile(path.join(prefab_root, "prefab.json"), string.format([[{
  "schema_version": 2,
  "name": "ocgcore",
  "version": "%s",
  "dependencies": []
}
]], pkgver))

        io.writefile(path.join(prefab_mod, "module.json"), [[{
  "export_libraries": [],
  "library_name": "libocgcore",
  "android": {}
}
]])

        for _, hdr in ipairs({"ocgapi.h", "card_data.h", "common.h"}) do
            local hdr_src = path.join(ocg_dir, hdr)
            if os.isfile(hdr_src) then
                os.cp(hdr_src, path.join(prefab_mod, "include", hdr))
            end
        end

        local numeric_api = tonumber(sdkver) or 21
        for _, item in ipairs(packaged_abis) do
            local aar_jni_dir = path.join(aar_stage, "jni", item.abi)
            os.mkdir(aar_jni_dir)
            os.cp(item.so_path, path.join(aar_jni_dir, "libocgcore.so"))

            local prefab_lib_dir = path.join(prefab_mod, "libs", "android." .. item.abi)
            os.mkdir(prefab_lib_dir)
            os.cp(item.so_path, path.join(prefab_lib_dir, "libocgcore.so"))
            io.writefile(path.join(prefab_lib_dir, "abi.json"), string.format([[{
  "abi": "%s",
  "api": %d,
  "ndk": 27,
  "stl": "c++_static",
  "static": false
}
]], item.abi, numeric_api))
        end

        local aar_file = path.join(out_dir, "ocgcore-android.aar")
        pack_zip_from_dir(aar_stage, aar_file)
        os.rm(work_root)

        local abi_names = {}
        for _, item in ipairs(packaged_abis) do
            table.insert(abi_names, item.abi)
        end
        print("Packaged Android artifacts for ABIs [%s]:", table.concat(abi_names, ", "))
        print("  - AAR (Gradle / Unity / Prefab v2): %s", aar_file)
        print("  - jniLibs + C/C++ headers ZIP     : %s", jnilibs_zip)
    end)
