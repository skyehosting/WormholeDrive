/// One thing that is written down in players' worlds and that every later version has to understand: whose it is, what it is called there and what it is.
/// File: which of our lists it stands in (SavedRecord). Since: the first version on record that saves it so.
record SavedThing(string File, string Since, string Of, string Name, string Is) {
  public bool SameAs(SavedThing other) => (File, Of, Name) == (other.File, other.Of, other.Name);
}
