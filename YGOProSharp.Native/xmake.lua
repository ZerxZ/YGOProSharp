-- xmake.lua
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
    -- 默认静态链接 libc++，使 libocgcore.so 自包含，免除宿主额外打包 libc++_shared.so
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

target("lua")
    -- 在 wasm 下构建为 object target，使 target("ocgcore") 产出的 libocgcore.a 自动合入全部 Lua 目标文件，
    -- 供 .NET browser-wasm 通过单个 <NativeFileReference> 静态链接。
    set_kind(is_plat("wasm") and "object" or "static")

    on_load(function (target)
        import("net.http")
        import("utils.archive")

        if not os.isdir(lua_src) then
            os.mkdir(deps_dir)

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

        target:add("includedirs", lua_src, {public = true})

        -- 对齐原 Premake: compileas "C++" 并排除独立 CLI、聚合源码以及 ocgcore 从未开启的危险标准库（os/debug/package/coroutine）
        local excluded_lua_files = {
            ["lcorolib.c"] = true,
            ["ldblib.c"] = true,
            ["linit.c"] = true,
            ["loadlib.c"] = true,
            ["loslib.c"] = true,
            ["ltests.c"] = true,
            ["lua.c"] = true,
            ["luac.c"] = true,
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
        -- 对齐 .NET 10 browser-wasm (WasmEnableExceptionHandling=true) 及现代浏览器原生 WASM 异常展开
        add_cxxflags("-fwasm-exceptions", {force = true})
    else
        set_symbols("hidden")
        add_cxxflags("-fPIC", {force = true})
    end

    if is_mode("debug") then
        add_defines("LUA_USE_APICHECK")
    end

    if is_plat("bsd") then
        add_defines("LUA_USE_POSIX")
    elseif is_plat("macosx") then
        add_defines("LUA_USE_MACOSX")
    elseif is_plat("linux") then
        add_defines("LUA_USE_LINUX")
    elseif is_plat("android") then
        add_defines("LUA_USE_LINUX")
        -- 固定使用 '.' 作为小数点，兼容各版本 Android Bionic libc 并避免区域设置干扰脚本解析
        add_defines("lua_getlocaledecpoint()='.'")
    elseif is_plat("wasm") then
        -- WASM 走纯 ISO C（不开启 popen/dlopen），固定小数点避免区域设置差异
        add_defines("lua_getlocaledecpoint()='.'")
    end

target("ocgcore")
    set_kind(is_plat("wasm") and "static" or "shared")
    add_deps("lua")
    add_defines("OCGCORE_EXPORT_FUNCTIONS")

    on_load(function (target)
        import("devel.git")

        local ocg_dir = path.join(os.projectdir(), "ygopro-core")
        if not os.isdir(ocg_dir) then
            git.clone("https://github.com/Fluorohydride/ygopro-core.git", {
                outputdir = ocg_dir,
                depth = 1
            })
        end

        target:add("files", path.join(ocg_dir, "*.cpp"))
        target:add("includedirs", ocg_dir, {public = true})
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
        add_cxflags("/utf-8", "/permissive-")
        add_defines("_CRT_SECURE_NO_WARNINGS")
    elseif is_plat("wasm") then
        set_symbols("hidden")
        add_cxflags("-fwasm-exceptions", {force = true})
    else
        -- 仅导出 ocgapi.h 标记为 OCGCORE_API 的 C 接口，隔离内部符号防止与宿主 Lua 运行时冲突
        set_symbols("hidden")
        if is_plat("linux") then
            add_syslinks("m", "dl")
            add_shflags("-Wl,-Bsymbolic", {force = true})
        elseif is_plat("android") then
            add_syslinks("m", "dl", "log")
            -- 满足 Android 15+ 64 位 ABI 强制要求的 16 KB ELF 页大小对齐，并启用 -Bsymbolic 隔离符号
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

target("ocgcore-wasm")
    set_enabled(is_plat("wasm"))
    set_kind("binary")
    add_deps("ocgcore")
    add_defines("OCGCORE_EXPORT_FUNCTIONS")
    add_files("wasm/ocgcore_wasm_entry.cpp")
    add_includedirs("ygopro-core")
    set_filename("ocgcore.mjs")

    if is_mode("release") then
        set_optimize("fastest")
    end

    add_cxflags("-fwasm-exceptions", {force = true})
    add_ldflags(
        "-fwasm-exceptions",
        "-sMODULARIZE=1",
        "-sEXPORT_ES6=1",
        "-sEXPORT_NAME=createOcgCoreModule",
        "-sENVIRONMENT=web,webview,worker,node",
        "-sNO_EXIT_RUNTIME=1",
        "-sMALLOC=emmalloc",
        "-sALLOW_MEMORY_GROWTH=1",
        "-sALLOW_TABLE_GROWTH=1",
        "-sINITIAL_MEMORY=16777216",
        "-sSTACK_SIZE=1048576",
        "-sWASM_BIGINT=1",
        "-sEXPORTED_FUNCTIONS=_set_script_reader,_set_card_reader,_set_message_handler,_create_duel,_create_duel_v2,_start_duel,_end_duel,_set_player_info,_get_log_message,_get_message,_process,_new_card,_new_tag_card,_query_card,_query_field_count,_query_field_card,_query_field_info,_set_responsei,_set_responseb,_preload_script,_default_script_reader,_ocgcore_wasm_card_data_size,_malloc,_free",
        "-sEXPORTED_RUNTIME_METHODS=addFunction,removeFunction,HEAPU8,HEAPU16,HEAPU32,HEAP32,UTF8ToString,stringToUTF8,lengthBytesUTF8",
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
