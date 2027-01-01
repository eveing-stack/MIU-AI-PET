#pragma once
#include <d3d11.h>
#include <memory>
#include <vector>

namespace Miu {
struct Point { float x,y,z; };
struct Particle { Point p,previous,rest; };
struct Cloth {
    std::vector<Particle> points;
    unsigned signature=0;
    float clock=0,remainder=0,elapsed=0;
    Point travel{},wind{},shift{},rotation{},velocity{};
};
enum class Camera { Flat, Cabin, Film };

// D3D resources belong to the device. The simulator belongs to the individual actor.
class Wardrobe {
    struct Pass;
    std::unique_ptr<Pass> pass;
public:
    Cloth main;
    Wardrobe();
    ~Wardrobe();
    bool render(ID3D11Device*,ID3D11DeviceContext*,ID3D11Buffer*,const float*,Cloth&,
                Camera camera=Camera::Flat,const float* scene=nullptr) noexcept;
};
}
