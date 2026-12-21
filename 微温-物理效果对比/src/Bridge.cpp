// Local adapter to the unmodified upstream XPBD sources. World units are DIPs.
#include "PositionBasedDynamics/XPBD.h"
#include <array>
#include <algorithm>
#include <cmath>
struct Edge { int a,b; double k,spring,drag; };
struct Pt {double x,y,z;};
using namespace PBD;
constexpr int N=42, Ring=24, F=40, B=41;
static double volume(const Vector3r& a,const Vector3r& b,const Vector3r& c,const Vector3r& d) {
    return (b-a).cross(c-a).dot(d-a)/6.0;
}
extern "C" __declspec(dllexport) int Project(Pt* p,const Pt* ref,const Edge* edge,int links,
                                           const double* inv,double h,int iterations) {
    if(links<1 || links>192) return 0;
    Vector3r x[N], target[N];
    double distance[192], lambda[192]={}, v0[16], pressure[16]={};
    for(int i=0;i<N;i++){
        x[i]=Vector3r(p[i].x,p[i].y,p[i].z);
        target[i]=Vector3r(ref[i].x,ref[i].y,ref[i].z);
    }
    for(int i=0;i<links;i++) distance[i]=(target[edge[i].a]-target[edge[i].b]).norm();
    for(int i=0;i<16;i++) v0[i]=volume(target[F],target[B],target[Ring+i],target[Ring+(i+1)%16]);
    for(int iter=0;iter<iterations;iter++){
        for(int j=0;j<links;j++){
            int i=iter%2==0?j:links-1-j;
            int a=edge[i].a,b=edge[i].b;
            Vector3r da,db;
            if(XPBD::solve_DistanceConstraint(x[a],inv[a],x[b],inv[b],distance[i],edge[i].k,h,lambda[i],da,db)){
                x[a]+=da; x[b]+=db;
            }
        }
        for(int j=0;j<16;j++) {
            int i=iter%2==0?j:15-j;
            int a=Ring+i,b=Ring+(i+1)%16;
            Vector3r df,dr,da,db;
            if(XPBD::solve_VolumeConstraint(x[F],inv[F],x[B],inv[B],x[a],inv[a],x[b],inv[b],
                        v0[i],0.06,h,pressure[i],df,dr,da,db)){
                x[F]+=df; x[B]+=dr; x[a]+=da; x[b]+=db;
            }
        }
    }
    for(int i=0;i<N;i++)p[i]={x[i].x(),x[i].y(),x[i].z()};
    return iterations*(links+16);
}

