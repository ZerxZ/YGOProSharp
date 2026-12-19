-- xmake.lua (knight00/ocgcore-KCG — AGPL-3.0-or-later)
add_rules("mode.debug", "mode.release")
set_languages("c11", "cxx17")
add_plugindirs("plugins")

if is_plat("windows") then
    if is_mode("release") then
        set_runtimes("MT")
    else
        set_runtimes("MTd")
    end
elseif is_plat("android") then
    -- 默认静态链接 libc++，使 libocgcore_kcg.so 自包含，免除宿主额外打包 libc++_shared.so
    set_runtimes("c++_static")
end

local lua_version = "5.4.8"
local lua_url = "https://www.lua.org/ftp/lua-" .. lua_version .. ".tar.gz"
local deps_dir = path.join(os.projectdir(), ".deps")
local lua_root = path.join(deps_dir, "lua-" .. lua_version)
local lua_src = path.join(lua_root, "src")
local lua_archive = path.join(deps_dir, "lua-" .. lua_version .. ".tar.gz")

local function native_rid()
    if is_plat("wasm") then
        return "browser-wasm"
    end

    local plat
    if is_plat("windows") then
        plat = "win"
    elseif is_plat("macosx") then
        plat = "osx"
    elseif is_plat("linux") then
        plat = "linux"
    elseif is_plat("android") then
        plat = "android"
    else
        plat = get_config("plat") or "unknown"
    end

    local arch
    if is_arch("arm64-v8a", "arm64", "aarch64") then
        arch = "arm64"
    elseif is_arch("x64", "x86_64", "amd64") then
        arch = "x64"
    else
        arch = get_config("arch") or "unknown"
    end

    return plat .. "-" .. arch
end

local function native_outdir()
    return path.join(os.projectdir(), "lib", native_rid())
end

target("lua_kcg")
    -- 在 wasm 下构建为 object target，使 target("ocgcore_kcg") 产出的 libocgcore_kcg.a 自动合入全部 Lua 目标文件，
    -- 供 .NET browser-wasm 通过单个 <NativeFileReference> 静态链接。
    set_kind(is_plat("wasm") and "object" or "static")

    on_load(function (target)
        import("net.http")
        import("utils.archive")

        if not os.isdir(lua_src) then
            os.mkdir(deps_dir)

            local sibling_lua = path.join(os.projectdir(), "..", "YGOProSharp.Native.Edo", ".deps", "lua-" .. lua_version)
            if os.isdir(path.join(sibling_lua, "src")) then
                os.cp(sibling_lua, lua_root)
            else
                if not os.isfile(lua_archive) then
                    http.download(lua_url, lua_archive)
                end

                local extract_dir = path.join(deps_dir, "_lua_extract")
                os.rm(extract_dir)
                os.mkdir(extract_dir)

                archive.extract(lua_archive, extract_dir)

                os.rm(lua_root)
                os.mv(path.join(extract_dir, "lua-" .. lua_version), lua_root)
                os.rm(extract_dir)
            end
        end

        target:add("includedirs", lua_src, {public = true})

        -- 对齐 knight00/ocgcore-KCG/lua/meson.build：以 C++ 模式编译核心 26 个 Lua 源文件，
        -- 确保 check_lua_stack_unwinding 的 C++ 异常展开校验通过。
        local excluded_lua_files = {
            ["lbitlib.c"] = true,
            ["lcorolib.c"] = true,
            ["ldblib.c"] = true,
            ["linit.c"] = true,
            ["loadlib.c"] = true,
            ["loslib.c"] = true,
            ["ltests.c"] = true,
            ["lua.c"] = true,
            ["luac.c"] = true,
            ["lutf8lib.c"] = true,
            ["onelua.c"] = true
        }
        for _, filepath in ipairs(os.files(path.join(lua_src, "*.c"))) do
            if not excluded_lua_files[path.filename(filepath)] then
                target:add("files", filepath, {sourcekind = "cxx"})
            end
        end
    end)

    if is_plat("windows") then
        add_cxxflags("/EHsc")
        add_defines("_CRT_SECURE_NO_WARNINGS")
    elseif is_plat("wasm") then
        set_symbols("hidden")
        add_cxxflags("-fwasm-exceptions", {force = true})
    else
        set_symbols("hidden")
        add_cxxflags("-fPIC", {force = true})
    end

    if is_plat("android") or is_plat("wasm") then
        add_defines("lua_getlocaledecpoint()='.'")
    end

target("ocgcore_kcg")
    set_kind(is_plat("wasm") and "static" or "shared")
    add_deps("lua_kcg")
    add_defines("OCGCORE_EXPORT_FUNCTIONS")
    add_files("shim/ocgcore_kcg_ext.cpp")

    on_load(function (target)
        import("devel.git")

        local ocg_dir = path.join(os.projectdir(), "ocgcore-KCG")
        if not os.isdir(ocg_dir) then
            local local_ext = path.join(os.projectdir(), "..", ".external", "ocgcore-KCG")
            if os.isfile(path.join(local_ext, "ocgapi.h")) then
                git.clone(local_ext, {
                    outputdir = ocg_dir,
                    depth = 1
                })
            else
                git.clone("https://github.com/knight00/ocgcore-KCG.git", {
                    outputdir = ocg_dir,
                    depth = 1
                })
            end
        end

        -- 旧版单卡素材查询仅保留素材位，无法定位宿主。只修正构建副本，保留上游检出原样。
        for _, source in ipairs(os.files(path.join(ocg_dir, "*.cpp"))) do
            if path.filename(source) == "ocgapi.cpp" then
                local text = io.readfile(source)
                local fixed, count = text:gsub("(get_field_card%(info%.con, %(info%.loc & )LOCATION_OVERLAY", "%1~LOCATION_OVERLAY")
                if count > 0 then
                    local stage = path.join(os.projectdir(), "build", "overlay-query")
                    os.mkdir(stage)
                    source = path.join(stage, "ocgapi.cpp")
                    if not os.isfile(source) or io.readfile(source) ~= fixed then
                        io.writefile(source, fixed)
                    end
                end
            end
            target:add("files", source)
        end
        target:add("includedirs", ocg_dir, {public = true})
        target:add("includedirs", path.join(ocg_dir, "RNG"), {public = true})
    end)

    if is_mode("release") then
        set_optimize("fastest")
        if is_plat("windows") then
            set_policy("build.optimization.lto", true)
            add_cxflags("/wd4334")
        elseif is_plat("linux", "android") then
            set_strip("all")
        end
    end

    if is_plat("windows") then
        add_cxflags("/EHsc", "/utf-8", "/permissive-")
        add_defines("_CRT_SECURE_NO_WARNINGS", "NOMINMAX")
    elseif is_plat("wasm") then
        set_symbols("hidden")
        add_cxflags("-fwasm-exceptions", "-Wno-delete-incomplete", {force = true})
    else
        set_symbols("hidden")
        add_cxflags("-Wno-delete-incomplete")
        if is_plat("linux") then
            add_syslinks("m", "dl")
            add_shflags("-Wl,-Bsymbolic", {force = true})
        elseif is_plat("android") then
            add_syslinks("m", "dl", "log")
            add_shflags("-Wl,-Bsymbolic", "-Wl,-z,max-page-size=16384", {force = true})
        end
    end

    after_build(function (target)
        local outdir = native_outdir()
        os.mkdir(outdir)

        os.cp(target:targetfile(), outdir)

        if is_plat("windows") then
            local name = path.basename(target:targetfile())
            os.trycp(path.join(target:targetdir(), name .. ".lib"), outdir)
            os.trycp(path.join(target:targetdir(), name .. ".pdb"), outdir)
        end
    end)

target("ocgcore_kcg-wasm")
    set_enabled(is_plat("wasm"))
    set_kind("binary")
    add_deps("ocgcore_kcg")
    add_defines("OCGCORE_EXPORT_FUNCTIONS")
    add_files("wasm/ocgcore_kcg_wasm_entry.cpp")
    add_includedirs("ocgcore-KCG")
    set_filename("ocgcore_kcg.mjs")

    if is_mode("release") then
        set_optimize("fastest")
    end

    add_cxflags("-fwasm-exceptions", {force = true})
    add_ldflags(
        "-fwasm-exceptions",
        "-sMODULARIZE=1",
        "-sEXPORT_ES6=1",
        "-sEXPORT_NAME=createKcgOcgCoreModule",
        "-sENVIRONMENT=web,webview,worker,node",
        "-sNO_EXIT_RUNTIME=1",
        "-sMALLOC=emmalloc",
        "-sALLOW_MEMORY_GROWTH=1",
        "-sALLOW_TABLE_GROWTH=1",
        "-sINITIAL_MEMORY=16777216",
        "-sSTACK_SIZE=1048576",
        "-sWASM_BIGINT=1",
        "-sEXPORTED_FUNCTIONS=_OCG_GetVersion,_OCG_CreateDuel,_OCG_DestroyDuel,_OCG_DuelNewCard,_OCG_StartDuel,_OCG_DuelProcess,_OCG_DuelGetMessage,_OCG_DuelSetResponse,_OCG_LoadScript,_OCG_DuelQueryCount,_OCG_DuelQuery,_OCG_DuelQueryLocation,_OCG_DuelQueryField,_OCG_KcgCreateCardsData,_OCG_KcgCardsDataAddCard,_OCG_KcgClearCardsData,_OCG_KcgDestroyCardsData,_ocgcore_kcg_wasm_abi_sizes,_malloc,_free",
        "-sEXPORTED_RUNTIME_METHODS=addFunction,removeFunction,HEAPU8,HEAPU16,HEAPU32,HEAP32,HEAPU64,UTF8ToString,stringToUTF8,lengthBytesUTF8",
        {force = true}
    )

    after_build(function (target)
        local distdir = path.join(os.projectdir(), "wasm", "dist")
        os.mkdir(distdir)

        local js_file = target:targetfile()
        local wasm_file = path.join(target:targetdir(), path.basename(js_file) .. ".wasm")
        os.cp(js_file, distdir)
        if os.isfile(wasm_file) then
            os.cp(wasm_file, distdir)
        else
            raise("Expected Emscripten WebAssembly output not found: " .. wasm_file)
        end
    end)
