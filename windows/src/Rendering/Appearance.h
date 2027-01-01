// MIU actor constants are shared by the desktop, studio, exports, cabin and welcome film.
#pragma once
#include <d3d11.h>
#include <wrl/client.h>
#include "Wardrobe.h"

struct Appearance {
    Miu::Wardrobe outfit;
    Microsoft::WRL::ComPtr<ID3D11Buffer> params;
    static constexpr UINT iblBytes=(512*256+256*128+128*64+64*32+32*16+16*8+64*32)*8;
    bool setMap(ID3D11Device* device,ID3D11DeviceContext* ctx,const BYTE* pos,UINT length){
        if(!pos||length!=iblBytes)return false;
        Microsoft::WRL::ComPtr<ID3D11ShaderResourceView> views[2];
        for(UINT i=0;i<2;i++){
            D3D11_TEXTURE2D_DESC d={i?64u:512u,i?32u:256u,i?1u:6u,1,DXGI_FORMAT_R16G16B16A16_FLOAT,
                {1,0},D3D11_USAGE_IMMUTABLE,D3D11_BIND_SHADER_RESOURCE};
            D3D11_SUBRESOURCE_DATA sub[6]={};
            for(UINT m=0;m<d.MipLevels;m++){
                sub[m]={pos,(d.Width>>m)*8,0};
                pos+=sub[m].SysMemPitch*(d.Height>>m);
            }
            Microsoft::WRL::ComPtr<ID3D11Texture2D> tex;
            if(FAILED(device->CreateTexture2D(&d,sub,&tex))||
               FAILED(device->CreateShaderResourceView(tex.Get(),nullptr,&views[i])))return false;
        }
        ID3D11ShaderResourceView* pair[]={views[0].Get(),views[1].Get()};
        ctx->PSSetShaderResources(2,2,pair);ctx->CSSetShaderResources(2,2,pair);
        return true;
    }
    bool init(ID3D11Device* device,ID3D11DeviceContext* ctx){
        D3D11_BUFFER_DESC b={46*16,D3D11_USAGE_DEFAULT,D3D11_BIND_CONSTANT_BUFFER};
        if(FAILED(device->CreateBuffer(&b,nullptr,&params)))return false;
        ctx->PSSetConstantBuffers(1,1,params.GetAddressOf());
        ctx->CSSetConstantBuffers(1,1,params.GetAddressOf());
        D3D11_SAMPLER_DESC d={};
        d.Filter=D3D11_FILTER_MIN_MAG_MIP_LINEAR;d.AddressU=D3D11_TEXTURE_ADDRESS_WRAP;
        d.AddressV=d.AddressW=D3D11_TEXTURE_ADDRESS_CLAMP;d.MaxLOD=5;d.ComparisonFunc=D3D11_COMPARISON_NEVER;
        Microsoft::WRL::ComPtr<ID3D11SamplerState> smp;
        if(FAILED(device->CreateSamplerState(&d,&smp)))return false;
        ctx->PSSetSamplers(1,1,smp.GetAddressOf());ctx->CSSetSamplers(1,1,smp.GetAddressOf());
        return true;
    }
};

