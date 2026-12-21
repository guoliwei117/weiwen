// Check all Mach-O slices and their signed pages in a packaged build.
const fs=require("fs"), path=require("path"), assert=require("assert"), crypto=require("crypto");
const root=process.argv[2], cpu=process.argv[3]==="arm64"?0x100000c:0x1000007;
const digest=data=>crypto.createHash("sha256").update(data).digest();
function validate(data,main){
 const be=p=>data.readUInt32BE(p), le=p=>data.readUInt32LE(p);
 if(be(0)===0xcafebabe){
  let cpus=[];
  for(let i=0;i<be(4);i++){
   const p=8+i*20, start=be(p+8);
   cpus.push(validate(data.subarray(start,start+be(p+12)),false));
  }
  assert(cpus.includes(cpu));return cpu;
 }
 assert.equal(le(0),0xfeedfacf);
 let offset=32,sig=0;
 for(let i=0;i<le(16);i++){if(le(offset)===29)sig=le(offset+8);offset+=le(offset+4)}
 assert(sig>0);assert.equal(be(sig),0xfade0cc0);
 const cd=sig+be(sig+16);
 assert.equal(be(cd),0xfade0c02);
 const start=cd+be(cd+16), limit=be(cd+32),step=2**data[cd+39],slots=be(cd+28);
 assert.equal(limit,sig);const width=data[cd+36],type=data[cd+37];assert(type===1||type===2);const hash=x=>crypto.createHash(type===1?"sha1":"sha256").update(x).digest();assert.equal(slots,Math.ceil(limit/step));
 for(let i=0;i<slots;i++)assert(hash(data.subarray(i*step,Math.min(limit,(i+1)*step))).equals(data.subarray(start+i*width,start+(i+1)*width)));
 if(main){assert.equal(type,2);
  for(let [index,name] of [[1,"Info.plist"],[3,"_CodeSignature/CodeResources"]])
   assert(digest(fs.readFileSync(path.join(root,name))).equals(data.subarray(start-index*32,start-index*32+32)));
  assert(data.includes(Buffer.from("Weiwen.dll")));
 }
 return le(4);
}
for(let f of fs.readdirSync(path.join(root,"MacOS"))){
 let arch=validate(fs.readFileSync(path.join(root,"MacOS",f)),f==="Weiwen");
 assert.equal(arch,cpu);console.log("OK",f);
}
