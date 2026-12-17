// Built against the fixed b12167 CUDA backend. Single NVIDIA SM120, batch=1.
// Q6_K * q8_1 uses the original dp4a helper and the same 4-warp reduction as mmvq.cu.
#include "vecdotq.cuh"
#include <cstdio>
#include <cstdlib>
namespace {
constexpr int V=248320, D=5120, K=98304, NB=D/QK_K;
static_assert(sizeof(block_q6_K)==210 && QI6_K==32 && VDR_Q6_K_Q8_1_MMVQ==2);
#define CHECK21(cmd) do{auto rc21=(cmd);if(rc21!=cudaSuccess){fprintf(stderr,"ROW21 CUDA %d %s\n",__LINE__,cudaGetErrorString(rc21));fflush(stderr);abort();}}while(0)
__global__ void quant21(const float *x, block_q8_1 *y) {
    int i=blockIdx.x*blockDim.x+threadIdx.x;
    const float v=x[i];
    const float m=warp_reduce_max<32>(fabsf(v)),d=m/127.f;
    const int8_t q=m==0?0:roundf(v/d);
    const int sum=warp_reduce_sum<32>((int)q);
    y[i>>5].qs[i&31]=q;
    if(!(i&31))y[i>>5].ds=make_half2(d,d*sum);
}
__global__ void project21(const block_q6_K *__restrict__ w,const block_q8_1 *__restrict__ x,
                           const int *__restrict__ ids,float *__restrict__ logits) {
    const int row=ids[blockIdx.x],tid=threadIdx.x;
    float val=0;
    #pragma unroll
    for(int ib=tid/16;ib<NB;ib+=8)
        val+=vec_dot_q6_K_q8_1(w,x+ib*8,row*NB+ib,2*(tid%16));
    __shared__ float s[96];
    if(tid>=32)s[tid-32]=val;
    __syncthreads();
    if(tid>=32)return;
    val+=s[tid]; val+=s[tid+32]; val+=s[tid+64];
    val=warp_reduce_sum<32>(val);
    if(!tid)logits[row]=val;
}
int *rows=nullptr;
block_q8_1 *qx=nullptr;
cudaEvent_t a,b;
}
extern "C" float v21_exec(void *context, const void *weights,const float *act,float *out,
        const int *upload, bool fence,bool timed){
    // Use only the pinned version's main stream. In conservative mode the caller
    // synchronizes the backend and this function synchronizes our default stream.
    cudaStream_t st=nullptr;
    if(!fence){
        auto ctx=static_cast<ggml_backend_cuda_context*>(context);
        if(ctx->device!=0 || !ctx->streams[0][0] || ctx->curr_stream_no!=0)abort();
        st=ctx->streams[0][0];
    }
    if(!rows){
        unsigned flags=0;
        if(st) CHECK21(cudaStreamGetFlags(st,&flags));
        CHECK21(cudaMalloc(&rows,sizeof(int)*K));
        CHECK21(cudaMalloc(&qx,sizeof(block_q8_1)*(D/32)));
        if(timed){ CHECK21(cudaEventCreate(&a));CHECK21(cudaEventCreate(&b)); }
        fprintf(stderr,"ROW21 allocated %zu stream=%u\n",K*sizeof(int)+sizeof(block_q8_1)*(D/32),flags);
    }
    if(timed)CHECK21(cudaEventRecord(a,st));
    if(upload)CHECK21(cudaMemcpyAsync(rows,upload,K*sizeof(int),cudaMemcpyHostToDevice,st));
    // Fill only logits, not weights. 0xfefefefe is finite and below any real logit.
    CHECK21(cudaMemsetAsync(out,0xfe,V*sizeof(float),st));
    quant21<<<D/256,256,0,st>>>(act,qx);
    project21<<<K,128,0,st>>>((const block_q6_K*)weights,qx,rows,out);
    CHECK21(cudaGetLastError());
    if(timed) CHECK21(cudaEventRecord(b,st));
    if(fence||timed)CHECK21(cudaStreamSynchronize(st));
    float ms=0;
    if(timed)CHECK21(cudaEventElapsedTime(&ms,a,b));
    return ms;
}
