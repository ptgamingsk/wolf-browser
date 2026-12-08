// Read-only live deployment probe. Never creates accounts or documents.
import assert from "node:assert/strict";
import { CLOUD_CONFIG } from "./cloud-config.mjs";
const {projectId,apiKey}=CLOUD_CONFIG;
assert.equal(projectId,"wolf-browser-31254");
assert.match(apiKey,/^AIza[A-Za-z0-9_-]{35}$/);
const base="https://firestore.googleapis.com/v1/projects/"+projectId+"/databases/(default)/documents";
for(const path of ["/wolfCloud/wolf-unauthenticated-probe", "/wolfCloud?pageSize=1"]){
  const res=await fetch(base+path,{redirect:"error",credentials:"omit",signal:AbortSignal.timeout(20000),headers:{Accept:"application/json"}});
  // Do not log any returned data, even if a rule is unexpectedly permissive.
  const body=await res.json();
  assert.equal(res.status,403,"Unauthenticated request was not rejected by Firestore");
  assert.equal(body.error?.status,"PERMISSION_DENIED","Expected Firestore permission denial");
  assert.match(body.error?.message??"",/Missing or insufficient permissions/i,"Expected denial from database security rules");
}
console.log("Live WOLF Firestore rejected unauthenticated document reads and collection listing. Account isolation still requires authenticated tests.");
