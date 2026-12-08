// Firestore rules test against the local emulator only. Never accesses the production project.
import { readFile } from "node:fs/promises";
import assert from "node:assert/strict";
import { initializeTestEnvironment, assertSucceeds, assertFails } from "@firebase/rules-unit-testing";
import { doc, collection, setDoc, getDoc, getDocs, deleteDoc, updateDoc } from "firebase/firestore";
import { test } from "node:test";

const projectId = "demo-wolf-security";
const host = process.env.FIRESTORE_EMULATOR_HOST;
assert.match(host ?? "", /^127\.0\.0\.1:\d+$/, "Refusing to run outside local emulator");
const port = Number(host.split(":")[1]);
const valid = {schema:1, salt:"A".repeat(24), iv:"B".repeat(16), cipher:"C".repeat(32)};
test("WOLF Cloud account isolation, verified email and document shape", {timeout:90000}, async () => {
  const env = await initializeTestEnvironment({
    projectId,
    firestore:{host:"127.0.0.1",port,rules:await readFile(new URL("./firestore.rules",import.meta.url),"utf8")}
  });
  try {
    await env.clearFirestore();
    const a=env.authenticatedContext("wolf-test-A",{email_verified:true}).firestore();
    const b=env.authenticatedContext("wolf-test-B",{email_verified:true}).firestore();
    const unverified=env.authenticatedContext("wolf-test-A",{email_verified:false}).firestore();
    const missingClaim=env.authenticatedContext("wolf-test-A").firestore();
    const anon=env.unauthenticatedContext().firestore();
    const A=db=>doc(db,"wolfCloud","wolf-test-A");
    const B=db=>doc(db,"wolfCloud","wolf-test-B");
    await assertSucceeds(setDoc(A(a),valid));
    const other={...valid,cipher:"D".repeat(32)};
    await assertSucceeds(setDoc(B(b),other));
    assert.deepEqual((await assertSucceeds(getDoc(A(a)))).data(),valid);
    assert.deepEqual((await assertSucceeds(getDoc(B(b)))).data(),other);
    for(const [db,target] of [[a,B],[b,A],[anon,A],[unverified,A],[missingClaim,A]]) {
      await assertFails(getDoc(target(db)));
      await assertFails(setDoc(target(db),valid));
      await assertFails(updateDoc(target(db),{cipher:"E".repeat(32)}));
    }
    await assertFails(setDoc(doc(a,"wolfCloud","uncreated-other-account"),valid));
    await assertFails(getDocs(collection(a,"wolfCloud")));
    await assertFails(getDocs(collection(anon,"wolfCloud")));
    // Deletion requires recent authentication. Explicit old timestamps avoid relying on emulator defaults.
    const now=Math.floor(Date.now()/1000);
    const fresh=env.authenticatedContext("wolf-test-A",{email_verified:true,auth_time:now-10}).firestore();
    const stale=env.authenticatedContext("wolf-test-A",{email_verified:true,auth_time:now-600}).firestore();
    const future=env.authenticatedContext("wolf-test-A",{email_verified:true,auth_time:now+600}).firestore();
    const freshB=env.authenticatedContext("wolf-test-B",{email_verified:true,auth_time:now-10}).firestore();
    const freshUnverified=env.authenticatedContext("wolf-test-A",{email_verified:false,auth_time:now-10}).firestore();
    for(const db of [stale,future,freshB,freshUnverified,anon,missingClaim])await assertFails(deleteDoc(A(db)));
    await assertFails(deleteDoc(B(fresh)));
    await assertFails(setDoc(doc(a,"unrelated","wolf-test-A"),valid));
    await assertFails(setDoc(A(a),{...valid,email:"synthetic@example.invalid"}));
    await assertFails(setDoc(A(a),{...valid,schema:2}));
    await assertFails(setDoc(A(a),{...valid,salt:"short"}));
    await assertFails(setDoc(A(a),{...valid,iv:"short"}));
    await assertFails(setDoc(A(a),{...valid,cipher:"short"}));
    await assertFails(setDoc(A(a),{...valid,cipher:"X".repeat(524313)}));
    await assertFails(setDoc(A(a),{schema:1,salt:valid.salt,iv:valid.iv}));
    assert.deepEqual((await assertSucceeds(getDoc(A(a)))).data(),valid);
    assert.deepEqual((await assertSucceeds(getDoc(B(b)))).data(),other);
    await assertSucceeds(updateDoc(A(a),{cipher:"F".repeat(32)}));
    assert.equal((await assertSucceeds(getDoc(A(a)))).data().cipher,"F".repeat(32));
    assert.deepEqual((await assertSucceeds(getDoc(B(b)))).data(),other);
    await assertSucceeds(deleteDoc(A(fresh)));
    assert.equal((await assertSucceeds(getDoc(A(a)))).exists(),false);
    assert.deepEqual((await assertSucceeds(getDoc(B(b)))).data(),other);
    // Deletion does not forbid subsequent explicit sync by the owner (documented limitation).
    await assertSucceeds(setDoc(A(a),valid));
    console.log("Verified: account isolation, verified email, bounded schema, no listing, fresh-owner deletion only, documented re-upload.");
  } finally {await env.cleanup();}
});
