import { splitAround } from './senses-game';

describe('splitAround', () => {
  it('splits the sentence around the highlighted word', () => {
    expect(splitAround('My aunt runs a shop.', 'runs')).toEqual(['My aunt ', 'runs', ' a shop.']);
  });

  it('keeps the sentence whole when the word is missing', () => {
    expect(splitAround('Run!', 'ran')).toEqual(['Run!', '', '']);
    expect(splitAround('Run!', null)).toEqual(['Run!', '', '']);
  });
});
