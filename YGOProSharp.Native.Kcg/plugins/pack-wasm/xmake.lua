task("pack-wasm")
    set_category("plugin")
    set_menu {
        usage = "xmake pack-wasm [options]",
        description = "Build and package knight00/ocgcore-KCG (ocgcore_kcg) for WebAssembly (ESM .mjs/.wasm + .NET browser-wasm libocgcore_kcg.a).",
        options = {
            {nil, "emsdk", "kv", nil, "Set Emscripten SDK directory (defaults to EMSDK environment variable)."},
            {"m", "mode", "kv", "release", "Build mode: release or debug (default: release)."},
            {"o", "out", "kv", nil, "Output directory for packaged WebAssembly artifacts (default: ../artifacts/wasm-kcg)."},
            {nil, "distroot", "kv", nil, "Override directory containing built ocgcore_kcg.mjs and ocgcore_kcg.wasm."},
            {nil, "libroot", "kv", nil, "Override native lib root directory containing browser-wasm/libocgcore_kcg.a."},
            {nil, "skip-build", "k", nil, "Package existing wasm/dist and lib/browser-wasm outputs without invoking Emscripten compilation."}
        }
    }
    on_run(function ()
        import("core.base.option")
        import("devel.git")
        import("utils.archive")

        local function verify_wasm_binary(wasm_path)
            local f = io.open(wasm_path, "rb")
            if not f then
                raise("Cannot open WebAssembly binary: " .. wasm_path)
            end
            local header = f:read(8)
            f:close()
            if not header or #header < 8 then
                raise("Invalid WebAssembly binary (file too small): " .. wasm_path)
            end
            local b1, b2, b3, b4, v1, v2, v3, v4 = header:byte(1, 8)
            if b1 ~= 0x00 or b2 ~= 0x61 or b3 ~= 0x73 or b4 ~= 0x6D then
                raise("Invalid WebAssembly magic header (expected \\0asm): " .. wasm_path)
            end
            if v1 ~= 0x01 or v2 ~= 0x00 or v3 ~= 0x00 or v4 ~= 0x00 then
                raise("Unexpected WebAssembly binary version (expected v1): " .. wasm_path)
            end
        end

        local function verify_ar_archive(ar_path)
            local f = io.open(ar_path, "rb")
            if not f then
                raise("Cannot open static archive: " .. ar_path)
            end
            local header = f:read(8)
            f:close()
            if header ~= "!<arch>\n" then
                raise("Invalid Unix ar archive header in " .. ar_path .. " (expected !<arch>\\n).")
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
        local wasm_dir = path.join(project_dir, "wasm")
        local dist_root = path.absolute(option.get("distroot") or path.join(wasm_dir, "dist"))
        local lib_root = path.absolute(option.get("libroot") or path.join(project_dir, "lib"))
        local out_dir = path.absolute(option.get("out") or path.join(project_dir, "..", "artifacts", "wasm-kcg"))
        local mode = tostring(option.get("mode") or "release")
        local skip_build = option.get("skip-build")

        if not skip_build then
            local emsdk = option.get("emsdk") or os.getenv("EMSDK")
            local cfg_args = { "f", "-c", "-P", project_dir, "-p", "wasm", "-a", "wasm32", "-m", mode, "-y" }
            if emsdk and #emsdk > 0 then
                table.insert(cfg_args, "--emsdk=" .. path.translate(emsdk))
            end
            print(">> Configuring xmake for KCG WebAssembly (wasm32, mode=%s)...", mode)
            os.execv("xmake", cfg_args)
            print(">> Building ocgcore_kcg (.NET browser-wasm libocgcore_kcg.a) and ocgcore_kcg-wasm (ESM)...")
            os.execv("xmake", { "build", "-P", project_dir, "ocgcore_kcg", "ocgcore_kcg-wasm" })
        end

        local mjs_path = path.join(dist_root, "ocgcore_kcg.mjs")
        local wasm_path = path.join(dist_root, "ocgcore_kcg.wasm")
        if not os.isfile(mjs_path) then
            raise("Missing Emscripten ESM loader: " .. mjs_path)
        end
        if not os.isfile(wasm_path) then
            raise("Missing WebAssembly binary: " .. wasm_path)
        end
        verify_wasm_binary(wasm_path)

        local static_lib_path = path.join(lib_root, "browser-wasm", "libocgcore_kcg.a")
        local has_static_lib = os.isfile(static_lib_path)
        if has_static_lib then
            verify_ar_archive(static_lib_path)
        elseif not skip_build then
            raise("Missing .NET browser-wasm static library: " .. static_lib_path)
        end

        local ocg_dir = path.join(project_dir, "ocgcore-KCG")
        if not os.isfile(path.join(ocg_dir, "ocgapi.h")) then
            print("Cloning knight00/ocgcore-KCG headers for WebAssembly package...")
            git.clone("https://github.com/knight00/ocgcore-KCG.git", {
                outputdir = ocg_dir,
                depth = 1
            })
        end

        local work_root = path.join(out_dir, "_staging")
        local pkg_stage = path.join(work_root, "wasm_kcg_pkg")
        os.rm(work_root)
        os.mkdir(path.join(pkg_stage, "dist"))
        os.mkdir(path.join(pkg_stage, "include"))

        os.cp(mjs_path, path.join(pkg_stage, "dist", "ocgcore_kcg.mjs"))
        os.cp(wasm_path, path.join(pkg_stage, "dist", "ocgcore_kcg.wasm"))

        for _, f in ipairs({ "index.mjs", "index.d.ts", "package.json" }) do
            local src = path.join(wasm_dir, f)
            if os.isfile(src) then
                os.cp(src, path.join(pkg_stage, f))
            end
        end

        for _, hdr in ipairs({ "ocgapi.h", "ocgapi_types.h", "ocgapi_constants.h" }) do
            local hdr_src = path.join(ocg_dir, hdr)
            if os.isfile(hdr_src) then
                os.cp(hdr_src, path.join(pkg_stage, "include", hdr))
            end
        end

        if os.isfile(path.join(ocg_dir, "LICENSE")) then
            os.cp(path.join(ocg_dir, "LICENSE"), path.join(pkg_stage, "LICENSE.AGPL"))
        end

        if has_static_lib then
            os.mkdir(path.join(pkg_stage, "browser-wasm"))
            os.cp(static_lib_path, path.join(pkg_stage, "browser-wasm", "libocgcore_kcg.a"))
        end

        local out_zip = path.join(out_dir, "ocgcore-kcg-wasm.zip")
        pack_zip_from_dir(pkg_stage, out_zip)
        os.rm(work_root)

        print("Packaged KCG WebAssembly bundle: %s", out_zip)
        print("  - Browser/Node ESM : dist/ocgcore_kcg.mjs + dist/ocgcore_kcg.wasm + index.mjs + index.d.ts")
        if has_static_lib then
            print("  - .NET browser-wasm: browser-wasm/libocgcore_kcg.a")
        end
    end)
