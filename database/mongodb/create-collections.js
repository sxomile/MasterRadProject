// Creates the collections that need a validator, or updates the validator if the collection already exists.
// Data is never changed. All other collections are created by MongoDB on the first insert.
//
//   mongosh mongodb://localhost:27017/MasterRadDb database/mongodb/create-collections.js

const fs = require('fs');
const path = require('path');
const suffix = '.validator.json';

for (const file of fs.readdirSync(__dirname).filter(f => f.endsWith(suffix)).sort()) {
  const name = file.slice(0, -suffix.length);
  const validator = JSON.parse(fs.readFileSync(path.join(__dirname, file), 'utf8'));
  const exists = db.getCollectionNames().includes(name);

  if (exists) {
    db.runCommand({ collMod: name, validator });
  } else {
    db.createCollection(name, { validator });
  }

  print(`${db.getName()}.${name}: ${exists ? 'validator updated' : 'created'}`);
}
