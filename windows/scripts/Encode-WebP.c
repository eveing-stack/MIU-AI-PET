#include "src/webp/encode.h"

// Lossless level 1 spends less CPU searching for a smaller bitstream, never changing pixel values.
__declspec(dllexport) size_t MiuEncodeBGRA(const uint8_t* pixels,int width,int height,int stride,uint8_t** output){
    WebPConfig config;
    WebPPicture picture;
    WebPMemoryWriter writer;
    *output=NULL;
    if(!WebPConfigInit(&config)||!WebPConfigLosslessPreset(&config,1)||!WebPPictureInit(&picture))return 0;
    config.exact=1;
    picture.use_argb=1;
    picture.width=width;
    picture.height=height;
    WebPMemoryWriterInit(&writer);
    picture.writer=WebPMemoryWrite;
    picture.custom_ptr=&writer;
    int ok=WebPPictureImportBGRA(&picture,pixels,stride)&&WebPEncode(&config,&picture);
    WebPPictureFree(&picture);
    if(!ok){WebPMemoryWriterClear(&writer);return 0;}
    *output=writer.mem;
    return writer.size;
}
