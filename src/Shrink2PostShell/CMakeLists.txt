cmake_minimum_required(VERSION 3.21)
project(Shrink2PostShell LANGUAGES CXX)

add_library(Shrink2PostShell SHARED
    Shrink2PostShell.def
    Shrink2PostShell.cpp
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
