cmake_minimum_required(VERSION 3.21)
project(Shrink2PostShell LANGUAGES CXX)

# Explorer loads this DLL, so it must not need the Visual C++ Redistributable.
set(CMAKE_MSVC_RUNTIME_LIBRARY "MultiThreaded$<$<CONFIG:Debug>:Debug>")

set(SHRINK2POST_VERSION "0.2.6" CACHE STRING "Shrink2Post release version")
if(NOT SHRINK2POST_VERSION MATCHES "^([0-9]+)\\.([0-9]+)\\.([0-9]+)$")
    message(FATAL_ERROR "SHRINK2POST_VERSION must use x.y.z syntax")
endif()
set(SHRINK2POST_VERSION_MAJOR "${CMAKE_MATCH_1}")
set(SHRINK2POST_VERSION_MINOR "${CMAKE_MATCH_2}")
set(SHRINK2POST_VERSION_PATCH "${CMAKE_MATCH_3}")
configure_file(
    Shrink2PostShellVersion.rc.in
    "${CMAKE_CURRENT_BINARY_DIR}/Shrink2PostShellVersion.rc"
    @ONLY
)

add_library(Shrink2PostShell SHARED
    Shrink2PostShell.def
    Shrink2PostShell.cpp
    "${CMAKE_CURRENT_BINARY_DIR}/Shrink2PostShellVersion.rc"
)

target_compile_features(Shrink2PostShell PRIVATE cxx_std_20)
target_compile_definitions(Shrink2PostShell PRIVATE
    UNICODE
    _UNICODE
    WIN32_LEAN_AND_MEAN
    NOMINMAX
)
target_compile_options(Shrink2PostShell PRIVATE
    /utf-8
    /W4
    /WX
    /permissive-
)
target_link_libraries(Shrink2PostShell PRIVATE
    advapi32
    ole32
    shell32
    shlwapi
)

add_executable(Shrink2PostShellSmokeTest
    ShellSmokeTest.cpp
)
target_compile_features(Shrink2PostShellSmokeTest PRIVATE cxx_std_20)
target_compile_definitions(Shrink2PostShellSmokeTest PRIVATE
    UNICODE
    _UNICODE
    WIN32_LEAN_AND_MEAN
    NOMINMAX
)
target_compile_options(Shrink2PostShellSmokeTest PRIVATE
    /utf-8
    /W4
    /WX
    /permissive-
)
target_link_libraries(Shrink2PostShellSmokeTest PRIVATE
    ole32
    shell32
)
