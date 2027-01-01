// The film presents directly to WPF through a shared D3D9Ex surface.
// Only capture and the compatibility path need to read the render target back.
#include <d3d11.h>
#include <d3d9.h>
#include <wrl/client.h>
#include <new>
#include "Appearance.h"
#include "miu_vs.h"
#include "miu_welcome.h"
#include "miu_lake.h"
#include "miu_relief.h"
using Microsoft::WRL::ComPtr;

struct Welcome : Appearance {
    ComPtr<ID3D11Device> device;
    ComPtr<ID3D11DeviceContext> context;
    ComPtr<ID3D11VertexShader> vs;
    ComPtr<ID3D11PixelShader> ps,lake;
    ComPtr<ID3D11RenderTargetView> panorama;
    ComPtr<ID3D11ShaderResourceView> reflections,relief;
    ComPtr<ID3D11SamplerState> filter;
    D3D11_VIEWPORT frame{},sky{};
    ComPtr<ID3D11Buffer> uniforms;
    ComPtr<ID3D11Texture2D> target,readback;
    ComPtr<ID3D11RenderTargetView> view;
    ComPtr<IDirect3D9Ex> d3d;
    ComPtr<IDirect3DDevice9Ex> bridge;
    ComPtr<IDirect3DTexture9> texture;
    ComPtr<IDirect3DSurface9> surface;
    UINT w=0,h=0;

    bool init(){
        D3D_FEATURE_LEVEL level=D3D_FEATURE_LEVEL_11_0;
        D3D11_BUFFER_DESC buf={48*sizeof(float),D3D11_USAGE_DEFAULT,D3D11_BIND_CONSTANT_BUFFER};
        D3D11_SAMPLER_DESC desc{};
        desc.Filter=D3D11_FILTER_MIN_MAG_MIP_LINEAR;
        desc.AddressU=desc.AddressV=desc.AddressW=D3D11_TEXTURE_ADDRESS_CLAMP;
        desc.MaxLOD=D3D11_FLOAT32_MAX;
        if(FAILED(D3D11CreateDevice(nullptr,D3D_DRIVER_TYPE_HARDWARE,nullptr,D3D11_CREATE_DEVICE_BGRA_SUPPORT,
            &level,1,D3D11_SDK_VERSION,&device,nullptr,&context))||
           !Appearance::init(device.Get(),context.Get())||
           FAILED(device->CreateVertexShader(petVS,sizeof(petVS),nullptr,&vs))||
           FAILED(device->CreatePixelShader(welcomePS,sizeof(welcomePS),nullptr,&ps))||
           FAILED(device->CreatePixelShader(lakePS,sizeof(lakePS),nullptr,&lake))||
           FAILED(device->CreateSamplerState(&desc,&filter))||
           FAILED(device->CreateBuffer(&buf,nullptr,&uniforms)))return false;
        context->PSSetSamplers(0,1,filter.GetAddressOf());
        context->IASetPrimitiveTopology(D3D11_PRIMITIVE_TOPOLOGY_TRIANGLELIST);
        context->VSSetShader(vs.Get(),nullptr,0);
        // Mountain topography does not change during playback. Generate it once.
        D3D11_TEXTURE2D_DESC shape={6144,384,1,1,DXGI_FORMAT_R16G16B16A16_FLOAT,{1,0},
            D3D11_USAGE_DEFAULT,D3D11_BIND_RENDER_TARGET|D3D11_BIND_SHADER_RESOURCE,0,0};
        ComPtr<ID3D11Texture2D> terrain;
        ComPtr<ID3D11RenderTargetView> map;
        ComPtr<ID3D11PixelShader> bake;
        if(FAILED(device->CreatePixelShader(reliefPS,sizeof(reliefPS),nullptr,&bake))||
           FAILED(device->CreateTexture2D(&shape,nullptr,&terrain))||
           FAILED(device->CreateRenderTargetView(terrain.Get(),nullptr,&map))||
           FAILED(device->CreateShaderResourceView(terrain.Get(),nullptr,&relief)))return false;
        D3D11_VIEWPORT field={0,0,(float)shape.Width,(float)shape.Height,0,1};
        context->RSSetViewports(1,&field);
        context->OMSetRenderTargets(1,map.GetAddressOf(),nullptr);
        context->PSSetShader(bake.Get(),nullptr,0);
        context->Draw(3,0);
        context->OMSetRenderTargets(0,nullptr,nullptr);
        context->PSSetShaderResources(1,1,relief.GetAddressOf());
        context->PSSetShader(ps.Get(),nullptr,0);
        context->PSSetConstantBuffers(0,1,uniforms.GetAddressOf());
        return true;
    }
    void attach(HWND hwnd){
        if(hwnd&&SUCCEEDED(Direct3DCreate9Ex(D3D_SDK_VERSION,&d3d))){
            D3DPRESENT_PARAMETERS desc={};
            desc.BackBufferWidth=desc.BackBufferHeight=1;
            desc.Windowed=TRUE;desc.SwapEffect=D3DSWAPEFFECT_DISCARD;desc.hDeviceWindow=hwnd;
            d3d->CreateDeviceEx(D3DADAPTER_DEFAULT,D3DDEVTYPE_HAL,hwnd,
                D3DCREATE_HARDWARE_VERTEXPROCESSING|D3DCREATE_FPU_PRESERVE|D3DCREATE_MULTITHREADED,
                &desc,nullptr,&bridge);
        }
    }
    bool connect(){
        HANDLE handle=nullptr;
        return bridge&&SUCCEEDED(bridge->CreateTexture(w,h,1,D3DUSAGE_RENDERTARGET,
            D3DFMT_A8R8G8B8,D3DPOOL_DEFAULT,&texture,&handle))&&handle&&
            SUCCEEDED(device->OpenSharedResource(handle,IID_PPV_ARGS(&target)))&&
            SUCCEEDED(texture->GetSurfaceLevel(0,&surface));
    }
    bool resize(UINT width,UINT height){
        context->OMSetRenderTargets(0,nullptr,nullptr);
        panorama.Reset();reflections.Reset();
        view.Reset();target.Reset();readback.Reset();surface.Reset();texture.Reset();
        w=width;h=height;
        if(!connect()){
            surface.Reset();texture.Reset();target.Reset();
            D3D11_TEXTURE2D_DESC desc={w,h,1,1,DXGI_FORMAT_B8G8R8A8_UNORM,{1,0},D3D11_USAGE_DEFAULT,D3D11_BIND_RENDER_TARGET};
            if(FAILED(device->CreateTexture2D(&desc,nullptr,&target)))return false;
        }
        if(FAILED(device->CreateRenderTargetView(target.Get(),nullptr,&view)))return false;
        // One HDR map for the landscape and the view of MIU from below. The extra
        // width is visible to sloping waves but lies outside the camera frustum.
        frame={0,0,(float)w,(float)h,0,1};
        sky=frame;
        sky.Width+=2*(h/10);
        D3D11_TEXTURE2D_DESC env={(UINT)sky.Width,h,0,1,DXGI_FORMAT_R16G16B16A16_FLOAT,{1,0},
            D3D11_USAGE_DEFAULT,D3D11_BIND_RENDER_TARGET|D3D11_BIND_SHADER_RESOURCE,0,D3D11_RESOURCE_MISC_GENERATE_MIPS};
        ComPtr<ID3D11Texture2D> hdr;
        if(FAILED(device->CreateTexture2D(&env,nullptr,&hdr))||
           FAILED(device->CreateRenderTargetView(hdr.Get(),nullptr,&panorama))||
           FAILED(device->CreateShaderResourceView(hdr.Get(),nullptr,&reflections)))return false;
        context->RSSetViewports(1,&frame);
        context->OMSetRenderTargets(1,view.GetAddressOf(),nullptr);
        return true;
    }
    void draw(bool night){
        if(night){
            context->RSSetViewports(1,&sky);
            context->OMSetRenderTargets(1,panorama.GetAddressOf(),nullptr);
            context->PSSetShader(lake.Get(),nullptr,0);
            context->Draw(3,0);
            context->OMSetRenderTargets(1,view.GetAddressOf(),nullptr);
            context->RSSetViewports(1,&frame);
            context->GenerateMips(reflections.Get());
            context->PSSetShaderResources(0,1,reflections.GetAddressOf());
            context->PSSetShader(ps.Get(),nullptr,0);
        }
        context->Draw(3,0);
        if(night){
            ID3D11ShaderResourceView* empty=nullptr;
            context->PSSetShaderResources(0,1,&empty);
        }
    }
    bool copy(BYTE* dest,UINT stride){
        if(stride<w*4)return false;
        if(!readback){
            D3D11_TEXTURE2D_DESC desc={w,h,1,1,DXGI_FORMAT_B8G8R8A8_UNORM,{1,0},D3D11_USAGE_STAGING,0,D3D11_CPU_ACCESS_READ};
            if(FAILED(device->CreateTexture2D(&desc,nullptr,&readback)))return false;
        }
        context->CopyResource(readback.Get(),target.Get());
        D3D11_MAPPED_SUBRESOURCE map={};
        if(FAILED(context->Map(readback.Get(),0,D3D11_MAP_READ,0,&map)))return false;
        for(UINT y=0;y<h;y++)memcpy(dest+y*stride,(BYTE*)map.pData+y*map.RowPitch,w*4);
        context->Unmap(readback.Get(),0);
        return true;
    }
};

extern "C" __declspec(dllexport) Welcome* CreateWelcome48(HWND hwnd){
    auto f=new(std::nothrow) Welcome;
    if(f&&!f->init()){delete f;return nullptr;}
    if(f&&hwnd)f->attach(hwnd);
    return f;
}
extern "C" __declspec(dllexport) void AttachWelcome(Welcome* f,HWND hwnd){if(f)f->attach(hwnd);}
extern "C" __declspec(dllexport) void ReleaseWelcome(Welcome* f){delete f;}
extern "C" __declspec(dllexport) int SizeWelcome(Welcome* f,UINT w,UINT h,IDirect3DSurface9** surface){
    if(!f||!surface||w<32||h<32||w>8192||h>8192||!f->resize(w,h))return 0;
    *surface=f->surface.Get();
    return 1;
}
extern "C" __declspec(dllexport) int WelcomeLighting(Welcome* f,const BYTE* bytes,UINT length){
    return f&&f->setMap(f->device.Get(),f->context.Get(),bytes,length);
}
extern "C" __declspec(dllexport) int DrawWelcome48(Welcome* f,const float* pose,const float* actor,BYTE* pixels,UINT stride){
    if(!f||!f->view)return 0;
    if(pose){
        if(!actor)return 0;
        if(!f->outfit.render(f->device.Get(),f->context.Get(),f->params.Get(),actor,f->outfit.main,Miu::Camera::Film,pose))return 0;
        f->context->UpdateSubresource(f->uniforms.Get(),0,nullptr,pose,0,0);
        f->draw(pose[31]>0);
        f->context->Flush();
    }
    return pixels?f->copy(pixels,stride):SUCCEEDED(f->device->GetDeviceRemovedReason());
}

