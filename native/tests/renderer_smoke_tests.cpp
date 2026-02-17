#include "renderer.h"

#include <iostream>
#include <stdexcept>

static void check(bool condition, const char *message) {
  if (!condition) {
    throw std::runtime_error(message);
  }
}

int main() {
  try {
    VulkanRenderer renderer;

    check(renderer.createEntity(0) == -1,
          "createEntity should reject unknown mesh ids");

    int boxMesh = renderer.createBoxMesh(1.0f, 1.0f, 1.0f, 0.7f, 0.7f, 0.7f);
    int planeMesh =
        renderer.createPlaneMesh(2.0f, 2.0f, 0.2f, 0.4f, 0.6f);
    check(boxMesh == 0, "first mesh id should be 0");
    check(planeMesh == 1, "second mesh id should be 1");

    int e0 = renderer.createEntity(boxMesh);
    int e1 = renderer.createEntity(planeMesh);
    check(e0 == 0, "first entity id should be 0");
    check(e1 == 1, "second entity id should be 1");
    check(renderer.getActiveEntityCount() == 2,
          "active entity count should be 2");

    float identity[16] = {1.0f, 0.0f, 0.0f, 0.0f, 0.0f, 1.0f, 0.0f, 0.0f,
                          0.0f, 0.0f, 1.0f, 0.0f, 0.0f, 0.0f, 0.0f, 1.0f};
    renderer.setEntityTransform(e0, identity);

    renderer.removeEntity(e0);
    check(renderer.getActiveEntityCount() == 1,
          "removing one entity should decrement active count");

    int eReused = renderer.createEntity(boxMesh);
    check(eReused == e0, "entity allocator should reuse freed slots");
    check(renderer.getActiveEntityCount() == 2,
          "active count should return to 2 after reuse");

    int d0 = renderer.createDebugEntity(boxMesh);
    check(d0 == 0, "first debug entity id should be 0");
    renderer.removeDebugEntity(d0);
    int dReused = renderer.createDebugEntity(boxMesh);
    check(dReused == d0, "debug entity allocator should reuse freed slots");

    renderer.clearDebugEntities();
    int dAfterClear = renderer.createDebugEntity(boxMesh);
    check(dAfterClear == 0,
          "debug entity ids should restart after clearDebugEntities");

    std::cout << "[PASS] Native renderer smoke tests passed" << std::endl;
    return 0;
  } catch (const std::exception &e) {
    std::cerr << "[FAIL] " << e.what() << std::endl;
    return 1;
  }
}
