if(NOT TARGET games-frame-pacing::swappy)
add_library(games-frame-pacing::swappy SHARED IMPORTED)
set_target_properties(games-frame-pacing::swappy PROPERTIES
    IMPORTED_LOCATION "/tmp/claude-1000/-home-kortie-Workspace-private-wordBattle/7fdb3a6e-bd0f-4638-86eb-f150f1038bad/scratchpad/gradle-home/caches/9.3.1/transforms/04b2a8205568aa58e03e4e5754698a1b/transformed/jetified-games-frame-pacing-2.1.2/prefab/modules/swappy/libs/android.arm64-v8a/libswappy.so"
    INTERFACE_INCLUDE_DIRECTORIES "/tmp/claude-1000/-home-kortie-Workspace-private-wordBattle/7fdb3a6e-bd0f-4638-86eb-f150f1038bad/scratchpad/gradle-home/caches/9.3.1/transforms/04b2a8205568aa58e03e4e5754698a1b/transformed/jetified-games-frame-pacing-2.1.2/prefab/modules/swappy/include"
    INTERFACE_LINK_LIBRARIES ""
)
endif()

if(NOT TARGET games-frame-pacing::swappy_static)
add_library(games-frame-pacing::swappy_static STATIC IMPORTED)
set_target_properties(games-frame-pacing::swappy_static PROPERTIES
    IMPORTED_LOCATION "/tmp/claude-1000/-home-kortie-Workspace-private-wordBattle/7fdb3a6e-bd0f-4638-86eb-f150f1038bad/scratchpad/gradle-home/caches/9.3.1/transforms/04b2a8205568aa58e03e4e5754698a1b/transformed/jetified-games-frame-pacing-2.1.2/prefab/modules/swappy_static/libs/android.arm64-v8a/libswappy_static.a"
    INTERFACE_INCLUDE_DIRECTORIES "/tmp/claude-1000/-home-kortie-Workspace-private-wordBattle/7fdb3a6e-bd0f-4638-86eb-f150f1038bad/scratchpad/gradle-home/caches/9.3.1/transforms/04b2a8205568aa58e03e4e5754698a1b/transformed/jetified-games-frame-pacing-2.1.2/prefab/modules/swappy_static/include"
    INTERFACE_LINK_LIBRARIES ""
)
endif()

