'use strict';

// The first download in a fresh browser profile can take longer than an
// interaction when multiple browsers start together. Keep the shorter default
// for the click or keystroke, report slow events and still verify completion.
module.exports=async function downloadFile(page,trigger) {
  const start=Date.now();
  const [file]=await Promise.all([page.waitForEvent('download',{timeout:30000}),trigger()]);
  const elapsed=Date.now()-start;
  if (elapsed>8000) console.warn('Download event took '+elapsed+' ms');
  const failure=await file.failure();
  if (failure) throw Error('Browser could not finish the download. '+failure);
  return file;
};
