# IdxMenu.TaskbarTap – native helper loaded into explorer.exe through the XAML diagnostics
# interface (InitializeXamlDiagnosticsEx). Build with MSVC and the Windows SDK:
#   cmake -S src/IdxMenu.TaskbarTap -B build/tap-x64 -A x64
#   cmake --build build/tap-x64 --config Release
cmake_minimum_required(VERSION 3.20)
project(IdxMenuTaskbarTap LANGUAGES CXX)

set(CMAKE_CXX_STANDARD 20)
set(CMAKE_CXX_STANDARD_REQUIRED ON)

add_library(IdxMenu.TaskbarTap SHARED TaskbarTap.cpp TaskbarTap.def)
target_compile_definitions(IdxMenu.TaskbarTap PRIVATE WIN32_LEAN_AND_MEAN NOMINMAX UNICODE _UNICODE)
target_compile_options(IdxMenu.TaskbarTap PRIVATE /W4 /permissive- /EHsc /utf-8 /bigobj)
target_link_libraries(IdxMenu.TaskbarTap PRIVATE windowsapp shell32)
# Static CRT: Explorer must not depend on a Visual C++ redistributable being installed.
set_property(TARGET IdxMenu.TaskbarTap PROPERTY MSVC_RUNTIME_LIBRARY "MultiThreaded$<$<CONFIG:Debug>:Debug>")
